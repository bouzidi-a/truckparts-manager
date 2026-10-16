using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Ventes;

public sealed record CertificatDetail(
    int Id, string Numero, int DocumentId, string DocumentNumero, int LigneDocumentId, string Code, string Designation, string? Reference,
    int ClientId, string ClientNom, string? ClientAdresse, string? NumeroSerie, DateTime DateDebutUtc, int Mois, DateTime DateFinUtc,
    string Conditions, string NomUtilisateur, DateTime CreeLeUtc, int NombreImpressions, int? ModeleVersionId)
{
    public bool EnCours(DateTime maintenantUtc) => DateFinUtc >= maintenantUtc.Date;
}

/// <summary>
/// Certificats de garantie (docs/08 §3.12) : un par pièce vendue (numéro de série facultatif), durée reprise de la fiche
/// article, conditions des réglages. Recherche par numéro de série, client, article ou document.
/// </summary>
public sealed class GarantieService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    ParametresService parametres,
    TimeProvider horloge)
{
    public const string Prefixe = "GR";

    /// <param name="mois">Durée ; vide = celle de la fiche article.</param>
    public async Task<Resultat<int>> CreerAsync(int documentId, int ligneId, string? numeroSerie, int? mois = null, string? conditions = null)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int>.Echec("Vous n'avez pas le droit de faire des certificats de garantie.");
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.Documents.AsNoTracking().Include(x => x.Lignes).Include(x => x.Client).SingleOrDefaultAsync(x => x.Id == documentId);
        if (d is null || d.Statut != StatutDocument.Valide || !TypesDocument.EstVente(d.Type))
            return Resultat<int>.Echec("Un certificat de garantie se fait sur un ticket, un BL ou une facture validés.");
        var ligne = d.Lignes.SingleOrDefault(l => l.Id == ligneId);
        if (ligne is null) return Resultat<int>.Echec("Cette ligne n'est pas sur le document.");
        var duree = mois ?? (ligne.ArticleId is { } aid ? await db.Articles.Where(a => a.Id == aid).Select(a => a.GarantieMois).SingleAsync() : 0);
        if (duree <= 0) return Resultat<int>.Echec("Indiquez la durée de la garantie en mois (la fiche article n'en a pas).");
        if (duree > 120) return Resultat<int>.Echec("Durée trop longue (120 mois au plus).");
        var deja = await db.CertificatsGarantie.CountAsync(c => c.LigneDocumentId == ligneId);
        if (deja >= ligne.Quantite) return Resultat<int>.Echec($"Il y a déjà {deja} certificat(s) pour cette ligne ({ligne.Quantite:0.###} pièce(s) vendue(s)).");
        var serie = Outils.Nettoyer(numeroSerie);
        if (serie is not null && await db.CertificatsGarantie.AnyAsync(c => c.NumeroSerie == serie && c.ArticleId == ligne.ArticleId))
            return Resultat<int>.Echec($"Le numéro de série {serie} a déjà un certificat.");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var reglages = await parametres.LireAsync<ReglagesApresVente>(ClesParametres.ApresVente);
        var debut = (d.DateUtc ?? maintenant).Date;
        var certificat = new CertificatGarantie
        {
            Numero = await NumerotationService.PrendreAsync(db, Prefixe, maintenant.Year), DocumentId = d.Id, DocumentNumero = d.Numero ?? "",
            LigneDocumentId = ligne.Id, ArticleId = ligne.ArticleId, Code = ligne.Code, Designation = ligne.Designation, Reference = ligne.Reference,
            ClientId = d.ClientId, ClientNom = d.ClientNom, NumeroSerie = serie, DateDebutUtc = debut, Mois = duree, DateFinUtc = debut.AddMonths(duree).AddDays(-1),
            Conditions = Outils.Nettoyer(conditions) ?? reglages.ConditionsGarantie, NomUtilisateur = session.NomUtilisateur, CreeLeUtc = maintenant,
        };
        db.CertificatsGarantie.Add(certificat);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.GarantieCreee, "CertificatGarantie", certificat.Id.ToString(),
            $"{certificat.Numero} — {certificat.Code} {serie} — {d.ClientNom} — {duree} mois");
        return Resultat<int>.Succes(certificat.Id);
    }

    public async Task<IReadOnlyList<CertificatDetail>> RechercherAsync(string? texte, int maximum = 300)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.CertificatsGarantie.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(texte))
        {
            var t = texte.Trim();
            requete = requete.Where(c => c.Numero.Contains(t) || c.DocumentNumero.Contains(t) || c.ClientNom.Contains(t) || c.Code.Contains(t)
                || c.Designation.Contains(t) || (c.NumeroSerie != null && c.NumeroSerie.Contains(t)));
        }
        var liste = await requete.OrderByDescending(c => c.CreeLeUtc).Take(maximum).ToListAsync();
        return liste.Select(c => Detail(c, null)).ToList();
    }

    public async Task<CertificatDetail?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var c = await db.CertificatsGarantie.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (c is null) return null;
        var adresse = await db.Documents.AsNoTracking().Where(d => d.Id == c.DocumentId).Select(d => d.ClientAdresse).SingleOrDefaultAsync();
        return Detail(c, adresse);
    }

    public async Task NoterImpressionAsync(int id, int? modeleVersionId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var c = await db.CertificatsGarantie.SingleOrDefaultAsync(x => x.Id == id);
        if (c is null) return;
        c.NombreImpressions++;
        c.ModeleVersionId ??= modeleVersionId;
        await db.SaveChangesAsync();
    }

    private static CertificatDetail Detail(CertificatGarantie c, string? adresse) =>
        new(c.Id, c.Numero, c.DocumentId, c.DocumentNumero, c.LigneDocumentId, c.Code, c.Designation, c.Reference, c.ClientId, c.ClientNom, adresse,
            c.NumeroSerie, c.DateDebutUtc, c.Mois, c.DateFinUtc, c.Conditions, c.NomUtilisateur, c.CreeLeUtc, c.NombreImpressions, c.ModeleVersionId);
}

public sealed record DocumentEchu(int Id, string Numero, DateTime DateUtc, DateTime EcheanceUtc, decimal Montant, decimal Reste, int JoursRetard);

public sealed record ClientEchu(
    int ClientId, string Code, string Nom, string? Telephone, decimal MontantEchu, int JoursRetard, int? DernierNiveau, DateTime? DerniereRelanceUtc,
    int NiveauPropose, bool RelanceRecente, IReadOnlyList<DocumentEchu> Documents)
{
    public string DerniereRelance => DernierNiveau is { } n ? $"niveau {n}" : "aucune";
}

public sealed record RelanceResume(int Id, int ClientId, string ClientNom, int Niveau, DateTime DateUtc, decimal MontantEchu, string Documents, string NomUtilisateur)
{
    public string NiveauLibelle => RelanceService.Libelle(Niveau);
}

/// <summary>Une lettre de relance prête à imprimer.</summary>
public sealed record LettreRelance(
    RelanceResume Relance, string? ClientAdresse, string? ClientIdentifiants, string Objet, string Texte, DateTime DateLimiteUtc,
    IReadOnlyList<DocumentEchu> Documents, int? ModeleVersionId);

/// <summary>
/// Lettres de relance (docs/08 §3.15) : les clients qui ont des documents échus (après la date d'échéance, ou N jours
/// sans échéance), le niveau proposé (1 amical, 2 ferme, 3 mise en demeure) d'après la dernière relance, et l'historique.
/// </summary>
public sealed class RelanceService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    ParametresService parametres,
    TimeProvider horloge)
{
    public static string Libelle(int niveau) => niveau switch { 1 => "Rappel amical", 2 => "Relance ferme", _ => "Mise en demeure" };

    public async Task<IReadOnlyList<ClientEchu>> EchusAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var reglages = await parametres.LireAsync<ReglagesApresVente>(ClesParametres.ApresVente);
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var clientsIds = await db.Documents.AsNoTracking().Where(d => d.Statut == StatutDocument.Valide && d.SensSolde > 0 && !d.Client.EstComptoir)
            .Select(d => d.ClientId).Distinct().ToListAsync();
        var soldes = await ComptesClients.SoldesAsync(db, clientsIds);
        var relances = await db.RelancesClients.AsNoTracking().Where(r => clientsIds.Contains(r.ClientId)).ToListAsync();
        var clients = await db.Clients.AsNoTracking().Where(c => clientsIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        var resultat = new List<ClientEchu>();
        foreach (var id in clientsIds.Where(i => soldes.GetValueOrDefault(i) > 0))
        {
            var echus = await EchusDuClientAsync(db, id, reglages, maintenant);
            if (echus.Count == 0) continue;
            var c = clients[id];
            var derniere = relances.Where(r => r.ClientId == id).MaxBy(r => r.DateUtc);
            var recente = derniere is not null && (maintenant - derniere.DateUtc).TotalDays < reglages.JoursEntreRelances;
            var niveau = derniere is null ? 1 : recente ? derniere.Niveau : Math.Min(derniere.Niveau + 1, 3);
            // On ne relance pas plus que ce que le client doit vraiment (un acompte non affecté réduit la dette).
            var montant = Math.Min(echus.Sum(e => e.Reste), soldes[id]);
            resultat.Add(new ClientEchu(id, c.Code, c.Nom, c.Telephone, montant, echus.Max(e => e.JoursRetard), derniere?.Niveau, derniere?.DateUtc,
                niveau, recente, echus));
        }
        return resultat.OrderByDescending(c => c.JoursRetard).ThenByDescending(c => c.MontantEchu).ToList();
    }

    /// <summary>Enregistre la relance (niveau choisi) et renvoie la lettre à imprimer.</summary>
    public async Task<Resultat<LettreRelance>> RelancerAsync(int clientId, int niveau)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<LettreRelance>.Echec("Vous n'avez pas le droit de relancer les clients.");
        if (niveau is < 1 or > 3) return Resultat<LettreRelance>.Echec("Le niveau de relance va de 1 à 3.");
        await using var db = await fabrique.CreateDbContextAsync();
        var reglages = await parametres.LireAsync<ReglagesApresVente>(ClesParametres.ApresVente);
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId);
        if (client is null) return Resultat<LettreRelance>.Echec("Client introuvable.");
        var echus = await EchusDuClientAsync(db, clientId, reglages, maintenant);
        if (echus.Count == 0) return Resultat<LettreRelance>.Echec($"{client.Nom} n'a aucun document échu.");
        var montant = Math.Min(echus.Sum(e => e.Reste), await ComptesClients.SoldeAsync(db, clientId));
        var relance = new RelanceClient
        {
            ClientId = clientId, Niveau = niveau, DateUtc = maintenant, MontantEchu = montant, Documents = string.Join(", ", echus.Select(e => e.Numero)),
            NomUtilisateur = session.NomUtilisateur,
        };
        db.RelancesClients.Add(relance);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.RelanceEnvoyee, "Client", clientId.ToString(), $"{Libelle(niveau)} — {client.Nom} — {montant:#,0.00} DA ({relance.Documents})");
        return Resultat<LettreRelance>.Succes(Lettre(relance, client, echus, reglages));
    }

    /// <summary>La lettre d'une relance déjà envoyée (réimpression : mêmes documents s'ils sont toujours dus).</summary>
    public async Task<LettreRelance?> LettreAsync(int relanceId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var relance = await db.RelancesClients.AsNoTracking().SingleOrDefaultAsync(r => r.Id == relanceId);
        if (relance is null) return null;
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == relance.ClientId);
        var reglages = await parametres.LireAsync<ReglagesApresVente>(ClesParametres.ApresVente);
        var numeros = relance.Documents.Split(", ", StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var echus = (await EchusDuClientAsync(db, relance.ClientId, reglages, relance.DateUtc)).Where(e => numeros.Contains(e.Numero)).ToList();
        return Lettre(relance, client, echus, reglages);
    }

    public async Task NoterImpressionAsync(int relanceId, int? modeleVersionId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var r = await db.RelancesClients.SingleOrDefaultAsync(x => x.Id == relanceId);
        if (r is null) return;
        r.ModeleVersionId ??= modeleVersionId;
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<RelanceResume>> HistoriqueAsync(int? clientId = null, int maximum = 500)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.RelancesClients.AsNoTracking();
        if (clientId is { } c) requete = requete.Where(r => r.ClientId == c);
        var liste = await requete.OrderByDescending(r => r.DateUtc).Take(maximum)
            .Join(db.Clients, r => r.ClientId, c => c.Id, (r, c) => new RelanceResume(r.Id, r.ClientId, c.Nom, r.Niveau, r.DateUtc, r.MontantEchu, r.Documents, r.NomUtilisateur))
            .ToListAsync();
        return liste.OrderByDescending(r => r.DateUtc).ToList();
    }

    private static async Task<List<DocumentEchu>> EchusDuClientAsync(TruckPartsDbContext db, int clientId, ReglagesApresVente reglages, DateTime maintenantUtc)
    {
        var ouverts = await ReglementService.DocumentsOuvertsAsync(db, clientId);
        var ids = ouverts.Select(o => o.Id).ToList();
        var echeances = await db.Documents.AsNoTracking().Where(d => ids.Contains(d.Id)).Select(d => new { d.Id, d.DateEcheanceUtc }).ToDictionaryAsync(d => d.Id, d => d.DateEcheanceUtc);
        return ouverts
            .Select(o =>
            {
                var date = o.DateUtc ?? o.CreeLeUtc;
                var echeance = echeances.GetValueOrDefault(o.Id) ?? date.Date.AddDays(reglages.JoursSansEcheance);
                return new DocumentEchu(o.Id, o.Numero ?? "", date, echeance, o.NetAPayer, o.Reste, (int)Math.Floor((maintenantUtc.Date - echeance.Date).TotalDays));
            })
            .Where(e => e.JoursRetard > 0)
            .OrderBy(e => e.EcheanceUtc).ToList();
    }

    private static LettreRelance Lettre(RelanceClient r, Client c, IReadOnlyList<DocumentEchu> echus, ReglagesApresVente reglages)
    {
        var limite = r.DateUtc.Date.AddDays(reglages.DelaiReglementJours);
        var valeurs = new Dictionary<string, string>
        {
            ["relance.montant"] = Impression.FormatImpression.Montant(r.MontantEchu),
            ["relance.date_limite"] = Impression.FormatImpression.Date(limite),
            ["relance.delai"] = reglages.DelaiReglementJours.ToString(),
            ["client.nom"] = c.Nom,
        };
        var texte = Impression.Variables.Remplacer(reglages.Texte(r.Niveau), valeurs, masquerLignesVides: false);
        return new LettreRelance(new RelanceResume(r.Id, r.ClientId, c.Nom, r.Niveau, r.DateUtc, r.MontantEchu, r.Documents, r.NomUtilisateur),
            string.Join(", ", new[] { c.Adresse, c.Ville }.Where(x => !string.IsNullOrWhiteSpace(x))), VenteService.Identifiants(c),
            reglages.Objet(r.Niveau), texte, limite, echus, r.ModeleVersionId);
    }
}
