using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Stock;

/// <param name="Source">Emplacement de départ ; vide = celui du dépôt de départ qui en a le plus.</param>
/// <param name="Destination">Emplacement d'arrivée ; vide = celui où l'article est déjà rangé dans le dépôt d'arrivée, sinon sa réception.</param>
public sealed record LigneTransfertSaisie(int ArticleId, decimal Quantite, string? Source = null, string? Destination = null);

public sealed class TransfertSaisie
{
    public int DepotSourceId { get; set; }
    public int DepotDestinationId { get; set; }
    public string? Transporteur { get; set; }
    public string? Note { get; set; }
    public List<LigneTransfertSaisie> Lignes { get; set; } = [];
}

public sealed record BonTransfertResume(int Id, string Numero, DateTime DateUtc, string DepotSourceNom, string DepotDestinationNom, int NombreLignes, decimal Quantite, string NomUtilisateur);

public sealed record LigneTransfertDetail(int Id, string Code, string Designation, decimal Quantite, string EmplacementSource, string EmplacementDestination, decimal CoutUnitaire)
{
    public decimal Valeur => Math.Round(Quantite * CoutUnitaire, 2, MidpointRounding.AwayFromZero);
}

public sealed record BonTransfertDetail(
    int Id, string Numero, DateTime DateUtc, string DepotSourceCode, string DepotSourceNom, string? DepotSourceAdresse,
    string DepotDestinationCode, string DepotDestinationNom, string? DepotDestinationAdresse, string? Transporteur, string? Note,
    string NomUtilisateur, int NombreImpressions, int? ModeleVersionId, IReadOnlyList<LigneTransfertDetail> Lignes)
{
    public decimal Valeur => Lignes.Sum(l => l.Valeur);
}

/// <summary>Article présent dans un dépôt (mode détaillé) : quantité totale rangée dans ce dépôt.</summary>
public sealed record ArticleDansDepot(int ArticleId, string Code, string Designation, decimal Quantite);

/// <summary>
/// Bons de transfert entre dépôts (docs/08 §3.20) : le stock part des emplacements d'un dépôt vers ceux d'un autre,
/// un mouvement « Transfert » par ligne, numéro BT sans trou. Demande le mode détaillé et le droit « inventaire.gerer ».
/// </summary>
public sealed class TransfertService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de faire des transferts de stock.";

    public async Task<bool> ModeDetailleAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return StockService.ModeDetaille(db);
    }

    /// <summary>Ce qui est rangé dans un dépôt (pour choisir quoi transférer).</summary>
    public async Task<IReadOnlyList<ArticleDansDepot>> ArticlesDuDepotAsync(int depotId, string? texte, int maximum = 200)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = from ae in db.ArticleEmplacements.AsNoTracking()
                      join a in db.Articles.AsNoTracking() on ae.ArticleId equals a.Id
                      where ae.Emplacement.DepotId == depotId && ae.Quantite > 0
                      select new { a.Id, a.Code, a.Designation, ae.Quantite };
        if (!string.IsNullOrWhiteSpace(texte))
        {
            var t = texte.Trim();
            requete = requete.Where(x => x.Code.Contains(t) || x.Designation.Contains(t));
        }
        var lignes = await requete.ToListAsync();
        return lignes.GroupBy(x => (x.Id, x.Code, x.Designation))
            .Select(g => new ArticleDansDepot(g.Key.Id, g.Key.Code, g.Key.Designation, g.Sum(x => x.Quantite)))
            .OrderBy(x => x.Code).Take(maximum).ToList();
    }

    public async Task<Resultat<int>> ValiderAsync(TransfertSaisie saisie)
    {
        if (!session.Peut(Permissions.InventaireGerer)) return Resultat<int>.Echec(Refus);
        if (saisie.DepotSourceId == saisie.DepotDestinationId) return Resultat<int>.Echec("Choisissez deux dépôts différents.");
        var lignes = saisie.Lignes.Where(l => l.Quantite != 0).ToList();
        if (lignes.Count == 0) return Resultat<int>.Echec("Ajoutez au moins une pièce à transférer.");
        if (lignes.Any(l => l.Quantite < 0)) return Resultat<int>.Echec("Les quantités doivent être positives.");

        await using var db = await fabrique.CreateDbContextAsync();
        if (!StockService.ModeDetaille(db))
            return Resultat<int>.Echec("Les transferts entre dépôts demandent le mode détaillé des emplacements (Plan et rangement › Réglages) : le stock de chaque dépôt est alors connu.");
        var depart = await db.Depots.SingleOrDefaultAsync(d => d.Id == saisie.DepotSourceId && d.Actif);
        var arrivee = await db.Depots.SingleOrDefaultAsync(d => d.Id == saisie.DepotDestinationId && d.Actif);
        if (depart is null || arrivee is null) return Resultat<int>.Echec("Choisissez le dépôt de départ et le dépôt d'arrivée.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var bon = new BonTransfert
        {
            DateUtc = maintenant, DepotSourceId = depart.Id, DepotSourceNom = depart.Nom, DepotDestinationId = arrivee.Id, DepotDestinationNom = arrivee.Nom,
            Transporteur = Outils.Nettoyer(saisie.Transporteur), Note = Outils.Nettoyer(saisie.Note),
            UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
        };
        var ordre = 0;
        foreach (var s in lignes)
        {
            var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == s.ArticleId);
            if (article is null) return Resultat<int>.Echec("Article introuvable.");
            var liens = StockService.Liens(db, article);
            var dansDepart = liens.Where(l => l.Emplacement.DepotId == depart.Id).ToList();

            ArticleEmplacement? de;
            if (string.IsNullOrWhiteSpace(s.Source))
                de = dansDepart.OrderByDescending(l => l.Quantite).ThenByDescending(l => l.Principal).FirstOrDefault();
            else
            {
                var code = CodesEmplacement.Simplifier(s.Source);
                de = dansDepart.FirstOrDefault(l => CodesEmplacement.Correspond(l.Emplacement.Code, s.Source));
                if (de is null) return Resultat<int>.Echec($"{article.Code} n'est pas rangé en {code} dans le dépôt {depart.Nom}.");
            }
            var disponible = dansDepart.Sum(l => l.Quantite);
            if (de is null || de.Quantite < s.Quantite)
                return Resultat<int>.Echec(de is null || disponible < s.Quantite
                    ? $"{article.Code} : il n'y en a que {disponible:0.###} dans le dépôt {depart.Nom}."
                    : $"{article.Code} : il n'y en a que {de.Quantite:0.###} en {de.Emplacement.Code} (faites une ligne par emplacement).");

            Emplacement vers;
            if (string.IsNullOrWhiteSpace(s.Destination))
                vers = liens.Where(l => l.Emplacement.DepotId == arrivee.Id && l.Emplacement.Actif)
                           .OrderByDescending(l => l.Principal).ThenByDescending(l => l.Quantite).Select(l => l.Emplacement).FirstOrDefault()
                       ?? await ReceptionAsync(db, arrivee.Id)
                       ?? throw new InvalidOperationException($"Le dépôt {arrivee.Code} n'a pas d'emplacement de réception.");
            else
            {
                var code = CodesEmplacement.Simplifier(s.Destination);
                var tel = CodesEmplacement.Normaliser(s.Destination);
                var trouve = await db.Emplacements.Include(e => e.Zone).Where(e => e.DepotId == arrivee.Id && (e.Code == tel || e.Code == code))
                    .OrderBy(e => e.Code == tel ? 0 : 1).FirstOrDefaultAsync();
                if (trouve is null || !trouve.Actif) return Resultat<int>.Echec($"L'emplacement {code} n'existe pas dans le dépôt {arrivee.Nom}.");
                vers = trouve;
            }
            var lienArrivee = liens.FirstOrDefault(l => l.EmplacementId == vers.Id) ?? StockService.Lier(db, article, vers, liens);
            de.Quantite -= s.Quantite;
            lienArrivee.Quantite += s.Quantite;

            bon.Lignes.Add(new LigneTransfert
            {
                Ordre = ++ordre, ArticleId = article.Id, Code = article.Code, Designation = article.Designation, Quantite = s.Quantite,
                EmplacementSource = de.Emplacement.Code, EmplacementDestination = vers.Code, CoutUnitaire = article.Pmp,
            });
            db.MouvementsStock.Add(new MouvementStock
            {
                Article = article, DateUtc = maintenant, Type = TypeMouvement.Transfert, Quantite = s.Quantite, StockApres = article.StockQte,
                CoutUnitaire = article.Pmp, Motif = $"{depart.Code} {de.Emplacement.Code} → {arrivee.Code} {vers.Code}",
                EmplacementSourceId = de.EmplacementId, EmplacementDestinationId = vers.Id,
                UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
            });
        }

        bon.Numero = await NumerotationService.PrendreAsync(db, BonTransfert.Prefixe, maintenant.Year);
        foreach (var m in db.MouvementsStock.Local.Where(m => m.Type == TypeMouvement.Transfert && m.Document is null)) m.Document = bon.Numero;
        db.BonsTransfert.Add(bon);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.TransfertDepot, "BonTransfert", bon.Id.ToString(),
            $"{bon.Numero} — {depart.Nom} → {arrivee.Nom} — {bon.Lignes.Count} ligne(s), {bon.Lignes.Sum(l => l.Quantite):0.###} pièce(s)");
        return Resultat<int>.Succes(bon.Id);
    }

    private static Task<Emplacement?> ReceptionAsync(TruckPartsDbContext db, int depotId) =>
        db.Emplacements.Include(e => e.Zone).Where(e => e.DepotId == depotId && e.Actif && e.Zone.Type == TypeZone.Reception)
            .OrderBy(e => e.OrdreParcours).FirstOrDefaultAsync();

    public async Task<IReadOnlyList<BonTransfertResume>> ListerAsync(DateTime? duUtc = null, DateTime? auUtc = null, int maximum = 500)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.BonsTransfert.AsNoTracking();
        if (duUtc is not null) requete = requete.Where(b => b.DateUtc >= duUtc);
        if (auUtc is not null) requete = requete.Where(b => b.DateUtc < auUtc);
        var bons = await requete.OrderByDescending(b => b.DateUtc).Take(maximum)
            .Select(b => new { b.Id, b.Numero, b.DateUtc, b.DepotSourceNom, b.DepotDestinationNom, b.NomUtilisateur, Lignes = b.Lignes.Select(l => l.Quantite).ToList() })
            .ToListAsync();
        return bons.Select(b => new BonTransfertResume(b.Id, b.Numero, b.DateUtc, b.DepotSourceNom, b.DepotDestinationNom, b.Lignes.Count, b.Lignes.Sum(), b.NomUtilisateur)).ToList();
    }

    public async Task<BonTransfertDetail?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var b = await db.BonsTransfert.AsNoTracking().Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Id == id);
        if (b is null) return null;
        var depots = await db.Depots.AsNoTracking().Where(d => d.Id == b.DepotSourceId || d.Id == b.DepotDestinationId).ToDictionaryAsync(d => d.Id);
        var de = depots.GetValueOrDefault(b.DepotSourceId);
        var vers = depots.GetValueOrDefault(b.DepotDestinationId);
        return new BonTransfertDetail(b.Id, b.Numero, b.DateUtc, de?.Code ?? "", b.DepotSourceNom, de?.Adresse, vers?.Code ?? "", b.DepotDestinationNom, vers?.Adresse,
            b.Transporteur, b.Note, b.NomUtilisateur, b.NombreImpressions, b.ModeleVersionId,
            b.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneTransfertDetail(l.Id, l.Code, l.Designation, l.Quantite, l.EmplacementSource, l.EmplacementDestination, l.CoutUnitaire)).ToList());
    }

    public async Task NoterImpressionAsync(int id, int? modeleVersionId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var b = await db.BonsTransfert.SingleOrDefaultAsync(x => x.Id == id);
        if (b is null) return;
        b.NombreImpressions++;
        b.ModeleVersionId ??= modeleVersionId;
        await db.SaveChangesAsync();
    }
}
