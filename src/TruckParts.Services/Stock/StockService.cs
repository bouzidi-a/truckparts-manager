using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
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
    /// <remarks>
    /// En mode détaillé (docs/09 §3), la quantité est aussi rangée ou prise par emplacement : une entrée va à
    /// <paramref name="destination"/> (sinon à l'emplacement principal, sinon en réception REC) ; une sortie se prend
    /// d'abord à l'emplacement principal, puis aux autres emplacements vendables dans l'ordre de passage.
    /// </remarks>
    internal static MouvementStock Appliquer(
        TruckPartsDbContext db, Article article, decimal quantite, TypeMouvement type, decimal coutUnitaire,
        string? motif, string? document, SessionUtilisateur session, DateTime maintenantUtc, Emplacement? destination = null)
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
        if (ModeDetaille(db)) Ranger(db, article, quantite, destination, mouvement);
        return mouvement;
    }

    // ---------- Mode détaillé : quantités par emplacement ----------

    /// <summary>Le mode détaillé est-il activé ? (lu dans les réglages du stock, une fois par contexte)</summary>
    internal static bool ModeDetaille(TruckPartsDbContext db)
    {
        if (ModesParContexte.TryGetValue(db, out var deja)) return deja.Valeur;
        var json = db.Parametres.Local.FirstOrDefault(p => p.Cle == ClesParametres.Stock)?.Valeur
            ?? db.Parametres.AsNoTracking().Where(p => p.Cle == ClesParametres.Stock).Select(p => p.Valeur).SingleOrDefault();
        var mode = !string.IsNullOrWhiteSpace(json) && (System.Text.Json.JsonSerializer.Deserialize<ReglagesStock>(json)?.ModeDetaille ?? false);
        ModesParContexte.AddOrUpdate(db, new Boite(mode));
        return mode;
    }

    private sealed record Boite(bool Valeur);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TruckPartsDbContext, Boite> ModesParContexte = new();

    /// <summary>Les emplacements de l'article (avec leur zone), y compris ceux ajoutés dans cette sauvegarde.</summary>
    internal static List<ArticleEmplacement> Liens(TruckPartsDbContext db, Article article)
    {
        if (article.Id != 0) db.ArticleEmplacements.Where(e => e.ArticleId == article.Id).Include(e => e.Emplacement).ThenInclude(e => e.Zone).Load();
        var liens = article.Emplacements
            .Concat(db.ArticleEmplacements.Local.Where(e => article.Id != 0 && e.ArticleId == article.Id))
            .Where(e => db.Entry(e).State != EntityState.Deleted)
            .Distinct().ToList();
        foreach (var l in liens)
        {
            l.Emplacement ??= db.Emplacements.Local.FirstOrDefault(e => e.Id == l.EmplacementId) ?? db.Emplacements.Single(e => e.Id == l.EmplacementId);
            if (l.Emplacement.Zone is null) db.Entry(l.Emplacement).Reference(e => e.Zone).Load();
        }
        return liens;
    }

    private static void Ranger(TruckPartsDbContext db, Article article, decimal quantite, Emplacement? destination, MouvementStock mouvement)
    {
        var liens = Liens(db, article);
        if (quantite > 0)
        {
            var cible = destination is not null
                ? liens.FirstOrDefault(l => l.EmplacementId == destination.Id) ?? Lier(db, article, destination, liens)
                : liens.FirstOrDefault(l => l.Principal) ?? Lier(db, article, Reception(db), liens);
            cible.Quantite += quantite;
            mouvement.EmplacementDestinationId = cible.EmplacementId;
            return;
        }
        var reste = -quantite;
        var ordre = liens.OrderByDescending(l => l.Principal).ThenByDescending(l => l.Emplacement.Zone.Vendable).ThenBy(l => l.Emplacement.OrdreParcours).ToList();
        foreach (var l in ordre)
        {
            if (reste <= 0) break;
            if (l.Quantite <= 0) continue;
            var pris = Math.Min(l.Quantite, reste);
            l.Quantite -= pris;
            reste -= pris;
            mouvement.EmplacementSourceId ??= l.EmplacementId;
        }
        // Plus sorti que rangé (stock déjà faux) : le manque se voit à l'emplacement principal, en négatif.
        if (reste > 0 && ordre.FirstOrDefault() is { } premier)
        {
            premier.Quantite -= reste;
            mouvement.EmplacementSourceId ??= premier.EmplacementId;
        }
    }

    internal static ArticleEmplacement Lier(TruckPartsDbContext db, Article article, Emplacement emplacement, List<ArticleEmplacement> liens)
    {
        if (emplacement.Zone is null && db.Entry(emplacement).State != EntityState.Added) db.Entry(emplacement).Reference(e => e.Zone).Load();
        var lien = new ArticleEmplacement
        {
            ArticleId = article.Id, EmplacementId = emplacement.Id, Emplacement = emplacement,
            Principal = liens.All(l => !l.Principal) && emplacement.Zone?.Vendable != false,
        };
        // Par la collection de l'article : marche aussi pour un article pas encore enregistré.
        article.Emplacements.Add(lien);
        liens.Add(lien);
        return lien;
    }

    /// <summary>L'emplacement « REC » (réception, pas encore rangé).</summary>
    private static Emplacement Reception(TruckPartsDbContext db) =>
        db.Emplacements.Local.FirstOrDefault(e => e.Code == "REC") ?? db.Emplacements.Include(e => e.Zone).OrderBy(e => e.DepotId).First(e => e.Code == "REC");

    /// <summary>
    /// Déplace une quantité d'un emplacement à un autre (docs/09 §5 — transfert) : le stock total ne change pas,
    /// un mouvement « Transfert » garde la trace (de → vers). Mode détaillé seulement ; droit « inventaire.gerer ».
    /// </summary>
    public async Task<Resultat> TransfererAsync(int articleId, string source, string destination, decimal quantite, string? motif = null)
    {
        if (!session.Peut(Permissions.InventaireGerer)) return Resultat.Echec("Vous n'avez pas le droit de déplacer le stock.");
        if (quantite <= 0) return Resultat.Echec("La quantité doit être positive.");
        await using var db = await fabrique.CreateDbContextAsync();
        if (!ModeDetaille(db))
            return Resultat.Echec("Les transferts demandent le mode détaillé des emplacements (Plan et rangement). En mode simple, changez l'emplacement principal sur la fiche article.");
        var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == articleId);
        if (article is null) return Resultat.Echec("Article introuvable.");
        var de = await EmplacementService.TrouverAsync(db, source);
        var vers = await EmplacementService.TrouverAsync(db, destination);
        if (de is null) return Resultat.Echec($"L'emplacement {source} n'existe pas.");
        if (vers is null || !vers.Actif) return Resultat.Echec($"L'emplacement {destination} n'existe pas ou n'est pas actif.");
        if (de.Id == vers.Id) return Resultat.Echec("Choisissez deux emplacements différents.");
        var liens = Liens(db, article);
        var depart = liens.FirstOrDefault(l => l.EmplacementId == de.Id);
        if (depart is null || depart.Quantite < quantite)
            return Resultat.Echec($"Il n'y a que {depart?.Quantite ?? 0:0.###} {article.Code} en {de.Code}.");
        var arrivee = liens.FirstOrDefault(l => l.EmplacementId == vers.Id) ?? Lier(db, article, vers, liens);
        depart.Quantite -= quantite;
        arrivee.Quantite += quantite;
        db.MouvementsStock.Add(new MouvementStock
        {
            Article = article, DateUtc = horloge.GetUtcNow().UtcDateTime, Type = TypeMouvement.Transfert, Quantite = quantite, StockApres = article.StockQte,
            CoutUnitaire = article.Pmp, Motif = Outils.Nettoyer(motif) ?? $"{de.Code} → {vers.Code}", EmplacementSourceId = de.Id, EmplacementDestinationId = vers.Id,
            UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
        });
        await db.SaveChangesAsync();
        return Resultat.Succes;
    }

    /// <summary>
    /// Mode détaillé : des emplacements vont être retirés de l'article (fiche, import) ; leur quantité passe à
    /// l'emplacement principal (un transfert la trace), pour que le stock ne disparaisse pas.
    /// </summary>
    internal static void ReporterVersPrincipal(TruckPartsDbContext db, Article article, IReadOnlyList<ArticleEmplacement> retires, SessionUtilisateur session, DateTime maintenantUtc)
    {
        if (!ModeDetaille(db)) return;
        var principal = article.Emplacements.FirstOrDefault(e => e.Principal && !retires.Contains(e));
        foreach (var r in retires.Where(r => r.Quantite != 0))
        {
            if (principal is null) continue;
            principal.Quantite += r.Quantite;
            db.MouvementsStock.Add(new MouvementStock
            {
                Article = article, DateUtc = maintenantUtc, Type = TypeMouvement.Transfert, Quantite = r.Quantite, StockApres = article.StockQte, CoutUnitaire = article.Pmp,
                Motif = "Emplacement retiré de la fiche article", EmplacementSourceId = r.EmplacementId, EmplacementDestinationId = principal.EmplacementId,
                UtilisateurId = session.UtilisateurId, NomUtilisateur = session.EstConnecte ? session.NomUtilisateur : "système",
            });
            r.Quantite = 0;
        }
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
