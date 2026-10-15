using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Stock;

public sealed record MouvementResume(
    long Id, DateTime DateUtc, int ArticleId, string ArticleCode, string ArticleDesignation, TypeMouvement Type,
    decimal Quantite, decimal StockApres, decimal? CoutUnitaire, string? Document, string? Motif, string NomUtilisateur)
{
    public string TypeLibelle => Libelles.Mouvement(Type);
    public bool EstEntree => Quantite > 0;
}

public sealed record FiltreMouvements(
    int? ArticleId = null, DateTime? DuUtc = null, DateTime? AuUtc = null, TypeMouvement? Type = null,
    string? Texte = null, int Maximum = 1000);

/// <summary>Mouvements de stock : le stock d'un article ne change jamais sans une ligne d'historique (docs/04).</summary>
public sealed class StockService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    /// <summary>Types de mouvement qu'un utilisateur peut saisir à la main (les autres viennent des documents).</summary>
    public static IReadOnlyList<TypeMouvement> TypesManuels { get; } = [TypeMouvement.Ajustement, TypeMouvement.Inventaire, TypeMouvement.Casse];

    /// <summary>
    /// Fixe le stock d'un article à <paramref name="nouvelleQuantite"/> (après comptage, casse…).
    /// Droit « stock.ajuster », motif obligatoire, écrit au journal d'audit.
    /// </summary>
    public async Task<Resultat> AjusterAsync(int articleId, decimal nouvelleQuantite, TypeMouvement type, string? motif)
    {
        if (!session.Peut(Permissions.StockAjuster)) return Resultat.Echec("Vous n'avez pas le droit d'ajuster le stock.");
        if (!TypesManuels.Contains(type)) return Resultat.Echec("Type d'ajustement invalide.");
        if (nouvelleQuantite < 0) return Resultat.Echec("Le stock ne peut pas être négatif.");
        if (string.IsNullOrWhiteSpace(motif)) return Resultat.Echec("Indiquez le motif de l'ajustement (ex. « comptage du 12/10 », « pièce cassée »).");

        await using var db = await fabrique.CreateDbContextAsync();
        var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == articleId);
        if (article is null) return Resultat.Echec("Article introuvable.");

        var ecart = nouvelleQuantite - article.StockQte;
        if (ecart == 0) return Resultat.Echec($"Le stock est déjà de {nouvelleQuantite:0.###}.");
        if (type == TypeMouvement.Casse && ecart > 0) return Resultat.Echec("Une casse diminue le stock : indiquez une quantité plus petite.");

        var avant = article.StockQte;
        Appliquer(db, article, ecart, type, 0, motif.Trim(), null, session, horloge.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.StockAjuste, "Article", article.Id.ToString(),
            $"{article.Code} : {avant:0.###} → {nouvelleQuantite:0.###} ({Libelles.Mouvement(type)}) — {motif.Trim()}");
        return Resultat.Succes;
    }

    public async Task<IReadOnlyList<MouvementResume>> ListerAsync(FiltreMouvements filtre)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.MouvementsStock.AsNoTracking();
        if (filtre.ArticleId is not null) requete = requete.Where(m => m.ArticleId == filtre.ArticleId);
        if (filtre.DuUtc is not null) requete = requete.Where(m => m.DateUtc >= filtre.DuUtc);
        if (filtre.AuUtc is not null) requete = requete.Where(m => m.DateUtc < filtre.AuUtc);
        if (filtre.Type is not null) requete = requete.Where(m => m.Type == filtre.Type);
        if (!string.IsNullOrWhiteSpace(filtre.Texte))
        {
            var reference = Normalisation.Reference(filtre.Texte);
            var texte = Normalisation.Texte(filtre.Texte);
            requete = requete.Where(m =>
                (reference.Length > 0 && m.Article.CodeNormalise.Contains(reference)) ||
                m.Article.DesignationRecherche.Contains(texte) ||
                (m.Document != null && m.Document.Contains(filtre.Texte.Trim())) ||
                (m.Motif != null && m.Motif.Contains(filtre.Texte.Trim())));
        }

        var voirCouts = session.Peut(Permissions.PrixAchatVoir);
        return await requete
            .OrderByDescending(m => m.DateUtc).ThenByDescending(m => m.Id)
            .Take(filtre.Maximum)
            .Select(m => new MouvementResume(m.Id, m.DateUtc, m.ArticleId, m.Article.Code, m.Article.Designation, m.Type,
                m.Quantite, m.StockApres, voirCouts ? m.CoutUnitaire : null, m.Document, m.Motif, m.NomUtilisateur))
            .ToListAsync();
    }

    /// <summary>
    /// Ajoute un mouvement et met à jour le stock de l'article (et son PMP pour une entrée avec un coût).
    /// À appeler dans la même transaction que le document qui en est la cause ; ne vérifie aucun droit.
    /// </summary>
    internal static MouvementStock Appliquer(
        TruckPartsDbContext db, Article article, decimal quantite, TypeMouvement type, decimal coutUnitaire,
        string? motif, string? document, SessionUtilisateur session, DateTime maintenantUtc)
    {
        if (quantite > 0 && coutUnitaire > 0)
        {
            article.Pmp = NouveauPmp(article.StockQte, article.Pmp, quantite, coutUnitaire);
            if (type is TypeMouvement.Achat or TypeMouvement.StockInitial) article.PrixAchatDernier = coutUnitaire;
        }
        article.StockQte += quantite;

        var mouvement = new MouvementStock
        {
            Article = article,
            DateUtc = maintenantUtc,
            Type = type,
            Quantite = quantite,
            StockApres = article.StockQte,
            CoutUnitaire = coutUnitaire > 0 ? coutUnitaire : article.Pmp,
            Motif = motif,
            Document = document,
            UtilisateurId = session.UtilisateurId,
            NomUtilisateur = session.EstConnecte ? session.NomUtilisateur : "système",
        };
        db.MouvementsStock.Add(mouvement);
        return mouvement;
    }

    /// <summary>
    /// Prix moyen pondéré : (stock × PMP + quantité reçue × coût) / (stock + quantité reçue), au centime près.
    /// Un stock négatif ou nul ne compte pas : le PMP devient le coût de l'entrée.
    /// </summary>
    public static decimal NouveauPmp(decimal stock, decimal pmp, decimal quantiteRecue, decimal cout)
    {
        var stockValorise = Math.Max(stock, 0);
        var total = stockValorise + quantiteRecue;
        if (total <= 0) return pmp;
        return Math.Round((stockValorise * pmp + quantiteRecue * cout) / total, 2, MidpointRounding.AwayFromZero);
    }
}
