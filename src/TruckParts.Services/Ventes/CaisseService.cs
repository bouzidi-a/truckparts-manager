using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Ventes;

public sealed record SessionCaisseResume(
    int Id, string NomUtilisateur, DateTime OuvertureUtc, decimal FondInitial, DateTime? ClotureUtc,
    decimal? Attendu, decimal? Compte, decimal? Ecart, string? NumeroZ)
{
    public bool Ouverte => ClotureUtc is null;
}

/// <summary>Une ligne du rapport Z : un mode de paiement et son total.</summary>
public sealed record TotalParMode(ModePaiement Mode, decimal Encaisse, decimal Rembourse)
{
    public string ModeLibelle => Libelles.Mode(Mode);
    public decimal Net => Encaisse - Rembourse;
}

/// <summary>Rapport de clôture de caisse (Z) : docs/08 §3.16.</summary>
public sealed record RapportZ(
    SessionCaisseResume Session, IReadOnlyList<TotalParMode> ParMode, decimal EspecesEncaissees, decimal EspecesRemboursees,
    decimal DepensesEspeces, decimal Attendu, int NombreVentes, decimal ChiffreAffaires, IReadOnlyList<DepenseResume> Depenses,
    decimal FournisseursEspeces = 0);

public sealed record DepenseResume(int Id, DateTime DateUtc, string Categorie, decimal Montant, ModePaiement Mode, string? Note, string NomUtilisateur)
{
    public string ModeLibelle => Libelles.Mode(Mode);
}

/// <summary>
/// Caisse (docs/03 M8) : chaque utilisateur ouvre sa caisse avec un fond, encaisse, puis clôture en comptant
/// les espèces ; l'écart est calculé et le rapport Z numéroté. Les espèces exigent une caisse ouverte.
/// </summary>
public sealed class CaisseService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    public async Task<SessionCaisseResume?> SessionOuverteAsync()
    {
        if (session.UtilisateurId is not { } utilisateur) return null;
        await using var db = await fabrique.CreateDbContextAsync();
        var s = await SessionOuverte(db, utilisateur);
        return s is null ? null : Resume(s);
    }

    public async Task<Resultat<int>> OuvrirAsync(decimal fondInitial)
    {
        if (session.UtilisateurId is not { } utilisateur) return Resultat<int>.Echec("Connectez-vous d'abord.");
        if (fondInitial < 0) return Resultat<int>.Echec("Le fond de caisse ne peut pas être négatif.");
        await using var db = await fabrique.CreateDbContextAsync();
        if (await SessionOuverte(db, utilisateur) is not null) return Resultat<int>.Echec("Votre caisse est déjà ouverte.");
        var s = new SessionCaisse
        {
            UtilisateurId = utilisateur, NomUtilisateur = session.NomUtilisateur,
            OuvertureUtc = horloge.GetUtcNow().UtcDateTime, FondInitial = fondInitial,
        };
        db.SessionsCaisse.Add(s);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.CaisseOuverte, "Caisse", s.Id.ToString(), $"Fond : {Montants.Texte(fondInitial)}");
        return Resultat<int>.Succes(s.Id);
    }

    /// <summary>Clôture la caisse ouverte : compte des espèces, écart avec l'attendu, numéro de rapport Z.</summary>
    public async Task<Resultat<RapportZ>> CloturerAsync(decimal especesComptees, string? note)
    {
        if (session.UtilisateurId is not { } utilisateur) return Resultat<RapportZ>.Echec("Connectez-vous d'abord.");
        if (especesComptees < 0) return Resultat<RapportZ>.Echec("Le montant compté ne peut pas être négatif.");
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var s = await SessionOuverte(db, utilisateur);
        if (s is null) return Resultat<RapportZ>.Echec("Votre caisse n'est pas ouverte.");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var rapport = await CalculerAsync(db, s);
        s.ClotureUtc = maintenant;
        s.Attendu = rapport.Attendu;
        s.Compte = especesComptees;
        s.Ecart = especesComptees - rapport.Attendu;
        s.Note = Outils.Nettoyer(note);
        s.NumeroZ = await NumerotationService.PrendreAsync(db, TypesDocument.PrefixeZ, maintenant.Year);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        await audit.EnregistrerAsync(AuditActions.CaisseCloturee, "Caisse", s.Id.ToString(),
            $"{s.NumeroZ} : attendu {Montants.Texte(rapport.Attendu)}, compté {Montants.Texte(especesComptees)}, écart {Montants.Texte(s.Ecart.Value)}");
        return Resultat<RapportZ>.Succes(rapport with { Session = Resume(s) });
    }

    public async Task<RapportZ?> RapportAsync(int sessionId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var s = await db.SessionsCaisse.AsNoTracking().SingleOrDefaultAsync(x => x.Id == sessionId);
        return s is null ? null : await CalculerAsync(db, s);
    }

    public async Task<IReadOnlyList<SessionCaisseResume>> ListerSessionsAsync(int maximum = 200)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var liste = await db.SessionsCaisse.AsNoTracking().OrderByDescending(s => s.Id).Take(maximum).ToListAsync();
        return liste.Select(Resume).ToList();
    }

    // ---------- Dépenses ----------

    public async Task<Resultat<int>> SaisirDepenseAsync(string categorie, decimal montant, ModePaiement mode, string? note)
    {
        if (!session.Peut(Permissions.DepensesSaisir)) return Resultat<int>.Echec("Vous n'avez pas le droit de saisir des dépenses.");
        if (string.IsNullOrWhiteSpace(categorie)) return Resultat<int>.Echec("Choisissez la catégorie de la dépense.");
        if (montant <= 0) return Resultat<int>.Echec("Le montant doit être positif.");
        await using var db = await fabrique.CreateDbContextAsync();
        int? sessionId = null;
        if (mode == ModePaiement.Especes)
        {
            var s = await SessionOuverte(db, session.UtilisateurId!.Value);
            if (s is null) return Resultat<int>.Echec("Une dépense en espèces sort de la caisse : ouvrez d'abord votre caisse.");
            sessionId = s.Id;
        }
        var depense = new Depense
        {
            DateUtc = horloge.GetUtcNow().UtcDateTime, Categorie = categorie.Trim(), Montant = montant, Mode = mode,
            Note = Outils.Nettoyer(note), SessionCaisseId = sessionId, UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
        };
        db.Depenses.Add(depense);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.DepenseSaisie, "Depense", depense.Id.ToString(),
            $"{depense.Categorie} : {Montants.Texte(montant)} ({Libelles.Mode(mode)})");
        return Resultat<int>.Succes(depense.Id);
    }

    public async Task<IReadOnlyList<DepenseResume>> ListerDepensesAsync(DateTime? duUtc, DateTime? auUtc)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Depenses.AsNoTracking();
        if (duUtc is not null) requete = requete.Where(d => d.DateUtc >= duUtc);
        if (auUtc is not null) requete = requete.Where(d => d.DateUtc < auUtc);
        return await requete.OrderByDescending(d => d.DateUtc)
            .Select(d => new DepenseResume(d.Id, d.DateUtc, d.Categorie, d.Montant, d.Mode, d.Note, d.NomUtilisateur))
            .ToListAsync();
    }

    internal static Task<SessionCaisse?> SessionOuverte(TruckPartsDbContext db, int utilisateurId) =>
        db.SessionsCaisse.Where(s => s.UtilisateurId == utilisateurId && s.ClotureUtc == null).OrderByDescending(s => s.Id).FirstOrDefaultAsync();

    private static async Task<RapportZ> CalculerAsync(TruckPartsDbContext db, SessionCaisse s)
    {
        var reglements = await db.Reglements.AsNoTracking().Where(r => r.SessionCaisseId == s.Id)
            .Select(r => new { r.Mode, r.Sens, r.Montant }).ToListAsync();
        var parMode = Enum.GetValues<ModePaiement>()
            .Select(m => new TotalParMode(m,
                reglements.Where(r => r.Mode == m && r.Sens > 0).Sum(r => r.Montant),
                reglements.Where(r => r.Mode == m && r.Sens < 0).Sum(r => r.Montant)))
            .Where(t => t.Encaisse != 0 || t.Rembourse != 0)
            .ToList();
        var depenses = await db.Depenses.AsNoTracking().Where(d => d.SessionCaisseId == s.Id)
            .Select(d => new DepenseResume(d.Id, d.DateUtc, d.Categorie, d.Montant, d.Mode, d.Note, d.NomUtilisateur)).ToListAsync();

        var fin = s.ClotureUtc ?? DateTime.MaxValue;
        var ventes = await db.Documents.AsNoTracking()
            .Where(d => d.UtilisateurId == s.UtilisateurId && d.Statut == StatutDocument.Valide && d.SensSolde != 0
                && d.DateUtc >= s.OuvertureUtc && d.DateUtc < fin)
            .Select(d => new { d.SensSolde, d.NetAPayer, d.Type }).ToListAsync();

        var especesIn = parMode.Where(p => p.Mode == ModePaiement.Especes).Sum(p => p.Encaisse);
        var especesOut = parMode.Where(p => p.Mode == ModePaiement.Especes).Sum(p => p.Rembourse);
        var depensesEspeces = depenses.Where(d => d.Mode == ModePaiement.Especes).Sum(d => d.Montant);
        // Espèces payées aux fournisseurs (moins leurs remboursements) pendant cette caisse (étape 5).
        var fournisseurs = await db.ReglementsFournisseurs.AsNoTracking().Where(r => r.SessionCaisseId == s.Id && r.Mode == ModePaiement.Especes)
            .Select(r => new { r.Sens, r.Montant }).ToListAsync();
        var fournisseursEspeces = fournisseurs.Sum(r => r.Sens * r.Montant);
        var attendu = s.FondInitial + especesIn - especesOut - depensesEspeces - fournisseursEspeces;
        return new RapportZ(Resume(s), parMode, especesIn, especesOut, depensesEspeces, attendu,
            ventes.Count(v => v.SensSolde > 0), ventes.Sum(v => v.SensSolde * v.NetAPayer), depenses, fournisseursEspeces);
    }

    private static SessionCaisseResume Resume(SessionCaisse s) =>
        new(s.Id, s.NomUtilisateur, s.OuvertureUtc, s.FondInitial, s.ClotureUtc, s.Attendu, s.Compte, s.Ecart, s.NumeroZ);
}

internal static class Montants
{
    public static string Texte(decimal montant) => $"{montant.ToString("#,0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} DA";

    /// <summary>Total d'une ligne : quantité × prix − remise, au centime près.</summary>
    public static decimal TotalLigne(decimal quantite, decimal prix, decimal remisePct) =>
        Math.Round(quantite * prix * (1 - remisePct / 100m), 2, MidpointRounding.AwayFromZero);
}
