using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;
using TruckParts.Services.Ventes;

namespace TruckParts.Services.Achats;

public sealed record ReglementFournisseurResume(
    int Id, string Numero, DateTime DateUtc, int FournisseurId, string FournisseurNom, int Sens, ModePaiement Mode, decimal Montant,
    string? NumeroCheque, string? Banque, DateTime? DateEcheanceUtc, string NomUtilisateur, string Documents)
{
    public string ModeLibelle => Libelles.Mode(Mode);
    public string SensLibelle => Sens > 0 ? "Payé au fournisseur" : "Remboursé par le fournisseur";
}

/// <summary>
/// Ce que le magasin doit à ses fournisseurs (docs/04 — Key rules, côté fournisseur) :
/// solde = solde initial + réceptions et factures directes − retours − règlements + remboursements.
/// </summary>
internal static class ComptesFournisseurs
{
    public static async Task<Dictionary<int, decimal>> SoldesAsync(TruckPartsDbContext db, IReadOnlyCollection<int> fournisseurIds)
    {
        var initiaux = await db.Fournisseurs.AsNoTracking().Where(f => fournisseurIds.Contains(f.Id)).Select(f => new { f.Id, f.SoldeInitial }).ToListAsync();
        var documents = await db.DocumentsAchats.AsNoTracking()
            .Where(d => d.FournisseurId != null && fournisseurIds.Contains(d.FournisseurId.Value) && d.Statut == StatutAchat.Valide && d.SensSolde != 0)
            .Select(d => new { FournisseurId = d.FournisseurId!.Value, d.SensSolde, d.Montant }).ToListAsync();
        var reglements = await db.ReglementsFournisseurs.AsNoTracking().Where(r => fournisseurIds.Contains(r.FournisseurId))
            .Select(r => new { r.FournisseurId, r.Sens, r.Montant }).ToListAsync();
        var soldes = initiaux.ToDictionary(f => f.Id, f => f.SoldeInitial);
        foreach (var d in documents) soldes[d.FournisseurId] += d.SensSolde * d.Montant;
        foreach (var r in reglements) soldes[r.FournisseurId] -= r.Sens * r.Montant;
        return soldes;
    }

    public static async Task<decimal> SoldeAsync(TruckPartsDbContext db, int fournisseurId) =>
        (await SoldesAsync(db, [fournisseurId])).GetValueOrDefault(fournisseurId);

    /// <summary>Montant déjà réglé sur chaque document (paiements − remboursements affectés).</summary>
    public static async Task<Dictionary<int, decimal>> PayesAsync(TruckPartsDbContext db, IReadOnlyCollection<int> documentIds)
    {
        if (documentIds.Count == 0) return [];
        var affectations = await db.AffectationsReglementsFournisseurs.AsNoTracking()
            .Where(a => documentIds.Contains(a.DocumentId))
            .Join(db.ReglementsFournisseurs, a => a.ReglementId, r => r.Id, (a, r) => new { a.DocumentId, a.Montant, r.Sens })
            .ToListAsync();
        return affectations.GroupBy(a => a.DocumentId).ToDictionary(g => g.Key, g => g.Sum(a => a.Sens * a.Montant));
    }
}

/// <summary>
/// Règlements fournisseurs (docs/03 M8) : payer une ou plusieurs réceptions ou factures (partiel possible, les plus
/// anciennes d'abord), chèques à échéance, remboursement d'un retour. Les espèces sortent de la caisse ouverte.
/// </summary>
public sealed class ReglementFournisseurService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de payer les fournisseurs.";

    public async Task<decimal> SoldeAsync(int fournisseurId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await ComptesFournisseurs.SoldeAsync(db, fournisseurId);
    }

    public async Task<IReadOnlyDictionary<int, decimal>> SoldesAsync(IReadOnlyCollection<int> fournisseurIds)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await ComptesFournisseurs.SoldesAsync(db, fournisseurIds);
    }

    /// <summary>Paie le fournisseur. Sans affectation précisée, le paiement solde ses documents les plus anciens d'abord.</summary>
    public Task<Resultat<int>> PayerAsync(int fournisseurId, PaiementSaisie paiement, IReadOnlyList<(int DocumentId, decimal Montant)>? affectations = null) =>
        EnregistrerAsync(fournisseurId, paiement, 1, affectations);

    /// <summary>Le fournisseur rend de l'argent (retour de pièces) : affecté aux retours ouverts.</summary>
    public Task<Resultat<int>> EncaisserRemboursementAsync(int fournisseurId, PaiementSaisie paiement, IReadOnlyList<(int DocumentId, decimal Montant)>? affectations = null) =>
        EnregistrerAsync(fournisseurId, paiement, -1, affectations);

    private async Task<Resultat<int>> EnregistrerAsync(int fournisseurId, PaiementSaisie paiement, int sens, IReadOnlyList<(int DocumentId, decimal Montant)>? affectations)
    {
        if (!session.Peut(Permissions.AchatsPayer)) return Resultat<int>.Echec(Refus);
        if (paiement.Montant <= 0) return Resultat<int>.Echec("Le montant doit être positif.");
        if (paiement.Mode == ModePaiement.Cheque && string.IsNullOrWhiteSpace(paiement.NumeroCheque)) return Resultat<int>.Echec("Indiquez le numéro du chèque.");

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var fournisseur = await db.Fournisseurs.SingleOrDefaultAsync(f => f.Id == fournisseurId);
        if (fournisseur is null) return Resultat<int>.Echec("Fournisseur introuvable.");

        int? sessionId = null;
        if (paiement.Mode == ModePaiement.Especes)
        {
            var caisse = await CaisseService.SessionOuverte(db, session.UtilisateurId!.Value);
            if (caisse is null) return Resultat<int>.Echec("Ouvrez d'abord votre caisse : les espèces sortent (ou entrent) dans la caisse.");
            sessionId = caisse.Id;
        }

        var ouverts = await OuvertsAsync(db, fournisseurId, sens);
        var lignes = new List<AffectationReglementFournisseur>();
        if (affectations is not null)
        {
            foreach (var (documentId, montant) in affectations.Where(a => a.Montant > 0))
            {
                var doc = ouverts.FirstOrDefault(o => o.Id == documentId);
                if (doc is null) return Resultat<int>.Echec("Un des documents est déjà réglé ou n'est pas de ce fournisseur.");
                if (montant > doc.Reste) return Resultat<int>.Echec($"{doc.Numero} : il ne reste que {Texte(doc.Reste)} à régler.");
                lignes.Add(new AffectationReglementFournisseur { DocumentId = documentId, Montant = montant });
            }
            if (lignes.Sum(l => l.Montant) > paiement.Montant) return Resultat<int>.Echec("Les montants affectés dépassent le paiement.");
        }
        else
        {
            var restant = paiement.Montant;
            foreach (var doc in ouverts.OrderBy(o => o.DateUtc).ThenBy(o => o.Id))
            {
                if (restant <= 0) break;
                var part = Math.Min(restant, doc.Reste);
                lignes.Add(new AffectationReglementFournisseur { DocumentId = doc.Id, Montant = part });
                restant -= part;
            }
        }

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var reglement = new ReglementFournisseur
        {
            Numero = await NumerotationService.PrendreAsync(db, TypesAchat.PrefixeReglement, maintenant.Year),
            DateUtc = maintenant, FournisseurId = fournisseurId, Sens = sens, Mode = paiement.Mode, Montant = paiement.Montant,
            NumeroCheque = Outils.Nettoyer(paiement.NumeroCheque), Banque = Outils.Nettoyer(paiement.Banque), DateEcheanceUtc = paiement.DateEcheanceUtc,
            SessionCaisseId = sessionId, UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur, Affectations = lignes,
        };
        db.ReglementsFournisseurs.Add(reglement);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        var numeros = ouverts.Where(o => lignes.Any(l => l.DocumentId == o.Id)).Select(o => o.Numero);
        await audit.EnregistrerAsync(AuditActions.ReglementFournisseur, "ReglementFournisseur", reglement.Id.ToString(),
            $"{reglement.Numero} — {fournisseur.Nom} — {(sens > 0 ? "payé" : "remboursé")} {Texte(paiement.Montant)} ({Libelles.Mode(paiement.Mode)})" +
            (lignes.Count > 0 ? $" : {string.Join(", ", numeros)}" : ""));
        return Resultat<int>.Succes(reglement.Id);
    }

    /// <summary>Réceptions et factures directes de ce fournisseur qui restent à payer, de la plus ancienne à la plus récente.</summary>
    public async Task<IReadOnlyList<AchatResume>> NonPayesAsync(int fournisseurId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return (await OuvertsAsync(db, fournisseurId, 1)).OrderBy(d => d.DateUtc).ToList();
    }

    /// <summary>Retours de ce fournisseur qu'il ne nous a pas encore remboursés.</summary>
    public async Task<IReadOnlyList<AchatResume>> RetoursNonRembourses(int fournisseurId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return (await OuvertsAsync(db, fournisseurId, -1)).OrderBy(d => d.DateUtc).ToList();
    }

    public async Task<IReadOnlyList<ReglementFournisseurResume>> ListerAsync(int? fournisseurId, DateTime? duUtc, DateTime? auUtc, int maximum = 1000)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.ReglementsFournisseurs.AsNoTracking();
        if (fournisseurId is not null) requete = requete.Where(r => r.FournisseurId == fournisseurId);
        if (duUtc is not null) requete = requete.Where(r => r.DateUtc >= duUtc);
        if (auUtc is not null) requete = requete.Where(r => r.DateUtc < auUtc);
        var liste = await requete.OrderByDescending(r => r.DateUtc).ThenByDescending(r => r.Id).Take(maximum)
            .Select(r => new
            {
                r.Id, r.Numero, r.DateUtc, r.FournisseurId, Nom = r.Fournisseur.Nom, r.Sens, r.Mode, r.Montant, r.NumeroCheque, r.Banque,
                r.DateEcheanceUtc, r.NomUtilisateur, Documents = r.Affectations.Select(a => a.Document.Numero).ToList(),
            })
            .ToListAsync();
        return liste.Select(r => new ReglementFournisseurResume(r.Id, r.Numero, r.DateUtc, r.FournisseurId, r.Nom, r.Sens, r.Mode, r.Montant,
            r.NumeroCheque, r.Banque, r.DateEcheanceUtc, r.NomUtilisateur, string.Join(", ", r.Documents))).ToList();
    }

    /// <summary>Chèques donnés aux fournisseurs dont l'échéance arrive (échéancier), du plus proche au plus lointain.</summary>
    public async Task<IReadOnlyList<ReglementFournisseurResume>> EcheancierAsync(DateTime depuisUtc)
    {
        var tous = await ListerAsync(null, null, null, 5000);
        return tous.Where(r => r.Sens > 0 && r.Mode == ModePaiement.Cheque && r.DateEcheanceUtc >= depuisUtc).OrderBy(r => r.DateEcheanceUtc).ToList();
    }

    private static async Task<List<AchatResume>> OuvertsAsync(TruckPartsDbContext db, int fournisseurId, int sens)
    {
        var docs = await db.DocumentsAchats.AsNoTracking()
            .Where(d => d.FournisseurId == fournisseurId && d.Statut == StatutAchat.Valide && d.SensSolde == sens)
            .ToListAsync();
        var payes = await ComptesFournisseurs.PayesAsync(db, docs.Select(d => d.Id).ToList());
        return docs.Select(d => new AchatResume(d.Id, d.Type, d.Statut, d.Numero, d.DateUtc, d.CreeLeUtc, d.FournisseurId, d.FournisseurNom,
                d.ReferenceFournisseur, d.Montant, payes.GetValueOrDefault(d.Id), d.SensSolde, null, d.NomUtilisateur, null, d.Motif))
            .Where(d => d.Reste > 0)
            .ToList();
    }

    private static string Texte(decimal montant) => $"{montant.ToString("#,0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} DA";
}
