using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Rapports;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Stock;

public sealed record QuantiteEmplacement(int EmplacementId, string Code, string Zone, bool Vendable, bool Principal, decimal Quantite, int OrdreParcours);

/// <summary>Une case du plan : une travée d'une allée (docs/09 §5.1).</summary>
public sealed record CasePlan(string Allee, string Travee, int Emplacements, int Articles, decimal Quantite, bool Surchargee, IReadOnlyList<string> Codes)
{
    public bool Vide => Articles == 0;
}

public sealed record AlleePlan(string Allee, IReadOnlyList<CasePlan> Travees);

public enum TypeControle
{
    SansEmplacement,
    EmplacementVide,
    PlusieursEmplacements,
    EnReceptionTropLongtemps,
    EnQuarantaineTropLongtemps,
    StockNegatifEmplacement,
}

public sealed record ControleRangement(TypeControle Type, string? Code, string? Designation, string? Emplacement, decimal? Quantite, DateTime? DepuisUtc, string Message)
{
    public string TypeLibelle => Type switch
    {
        TypeControle.SansEmplacement => "Sans emplacement",
        TypeControle.EmplacementVide => "Emplacement vide",
        TypeControle.PlusieursEmplacements => "À plusieurs endroits",
        TypeControle.EnReceptionTropLongtemps => "Pas encore rangé",
        TypeControle.EnQuarantaineTropLongtemps => "À renvoyer",
        _ => "Quantité négative",
    };
}

/// <summary>Suggestion de rangement (docs/09 §6) : le magasinier décide.</summary>
public sealed record SuggestionRangement(string Code, string Designation, string Classe, string? Emplacement, string Conseil);

/// <summary>
/// Rangement (docs/09 §3–§7) : mode simple / détaillé, quantités par emplacement, plan du magasin, contrôles,
/// suggestions de placement (classement ABC, pièces lourdes) et bon de préparation dans l'ordre de passage.
/// </summary>
public sealed class RangementService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    ParametresService parametres,
    TimeProvider horloge)
{
    public Task<ReglagesStock> ReglagesAsync() => parametres.LireAsync<ReglagesStock>(ClesParametres.Stock);

    /// <summary>
    /// Passe en mode détaillé (ou revient au mode simple). En passant au détaillé, le stock de chaque article est posé à
    /// son emplacement principal (ou en réception REC s'il n'en a pas) : le magasin range ensuite avec des transferts.
    /// </summary>
    public async Task<Resultat> DefinirReglagesAsync(ReglagesStock reglages)
    {
        if (!session.Peut(Permissions.ParametresModifier)) return Resultat.Echec("Vous n'avez pas le droit de modifier ces réglages.");
        var avant = await ReglagesAsync();
        if (reglages.ModeDetaille && !avant.ModeDetaille)
        {
            await using var db = await fabrique.CreateDbContextAsync();
            var rec = await db.Emplacements.OrderBy(e => e.DepotId).FirstAsync(e => e.Code == "REC");
            var articles = await db.Articles.Include(a => a.Emplacements).Where(a => a.StockQte != 0 || a.Emplacements.Any(e => e.Quantite != 0)).ToListAsync();
            foreach (var a in articles)
            {
                foreach (var e in a.Emplacements) e.Quantite = 0;
                var principal = a.Emplacements.FirstOrDefault(e => e.Principal);
                if (principal is null)
                {
                    principal = a.Emplacements.FirstOrDefault(e => e.EmplacementId == rec.Id);
                    if (principal is null)
                    {
                        principal = new ArticleEmplacement { EmplacementId = rec.Id, Principal = false };
                        a.Emplacements.Add(principal);
                    }
                }
                principal.Quantite = a.StockQte;
            }
            await db.SaveChangesAsync();
        }
        var r = await parametres.EnregistrerAsync(ClesParametres.Stock, reglages);
        if (r.Ok && reglages.ModeDetaille != avant.ModeDetaille)
            await audit.EnregistrerAsync(AuditActions.ParametresModifies, "Parametres", ClesParametres.Stock,
                reglages.ModeDetaille ? "emplacements en mode détaillé (quantités par emplacement)" : "emplacements en mode simple");
        return r;
    }

    /// <summary>Où est rangé un article et combien à chaque endroit (en mode simple : tout au principal).</summary>
    public async Task<IReadOnlyList<QuantiteEmplacement>> QuantitesAsync(int articleId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var detaille = StockService.ModeDetaille(db);
        var stock = await db.Articles.AsNoTracking().Where(a => a.Id == articleId).Select(a => a.StockQte).SingleOrDefaultAsync();
        var liens = await db.ArticleEmplacements.AsNoTracking().Where(e => e.ArticleId == articleId)
            .Select(e => new { e.EmplacementId, e.Emplacement.Code, Zone = e.Emplacement.Zone.Code, e.Emplacement.Zone.Vendable, e.Principal, e.Quantite, e.Emplacement.OrdreParcours })
            .ToListAsync();
        return liens.Select(l => new QuantiteEmplacement(l.EmplacementId, l.Code, l.Zone, l.Vendable, l.Principal,
                detaille ? l.Quantite : l.Principal ? stock : 0, l.OrdreParcours))
            .OrderByDescending(l => l.Principal).ThenBy(l => l.OrdreParcours).ToList();
    }

    /// <summary>
    /// Plan du magasin (docs/09 §5.1) : chaque allée et ses travées, avec le nombre d'articles rangés.
    /// <paramref name="recherche"/> : code ou référence d'un article → ses cases sont marquées (« où est 7422048719 ? »).
    /// </summary>
    public async Task<(IReadOnlyList<AlleePlan> Plan, IReadOnlyList<string> Trouves)> PlanAsync(string? recherche = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var detaille = StockService.ModeDetaille(db);
        var emplacements = await db.Emplacements.AsNoTracking().Where(e => e.Actif && e.Allee != null && e.Travee != null)
            .Select(e => new { e.Id, e.Code, Allee = e.Allee!, Travee = e.Travee!, e.PoidsMax }).ToListAsync();
        var liens = await db.ArticleEmplacements.AsNoTracking()
            .Join(db.Articles, l => l.ArticleId, a => a.Id, (l, a) => new { l.EmplacementId, l.ArticleId, l.Principal, l.Quantite, Stock = a.StockQte, Poids = a.PoidsKg })
            .ToListAsync();
        var trouves = new List<string>();
        if (!string.IsNullOrWhiteSpace(recherche))
        {
            var cle = Normalisation.Reference(recherche);
            var ids = await db.Articles.AsNoTracking().Where(a => a.CodeNormalise == cle || a.CodeBarres == recherche.Trim() || a.References.Any(r => r.NumeroNormalise == cle))
                .Select(a => a.Id).ToListAsync();
            trouves = emplacements.Where(e => liens.Any(l => ids.Contains(l.ArticleId) && l.EmplacementId == e.Id)).Select(e => e.Code).ToList();
        }
        var plan = emplacements.GroupBy(e => e.Allee).OrderBy(g => g.Key).Select(allee => new AlleePlan(allee.Key,
            allee.GroupBy(e => e.Travee).OrderBy(g => g.Key).Select(travee =>
            {
                var ids = travee.Select(e => e.Id).ToHashSet();
                var siens = liens.Where(l => ids.Contains(l.EmplacementId)).ToList();
                decimal Qte(decimal quantite, bool principal, decimal stock) => detaille ? quantite : principal ? stock : 0;
                var surcharge = travee.Any(e => e.PoidsMax is { } max && siens.Where(l => l.EmplacementId == e.Id).Sum(l => Qte(l.Quantite, l.Principal, l.Stock) * (l.Poids ?? 0)) > max);
                return new CasePlan(allee.Key, travee.Key, travee.Count(), siens.Select(l => l.ArticleId).Distinct().Count(),
                    siens.Sum(l => Qte(l.Quantite, l.Principal, l.Stock)), surcharge, travee.Select(e => e.Code).Order().ToList());
            }).ToList())).ToList();
        return (plan, trouves);
    }

    /// <summary>Ce qui est rangé dans une case du plan (une travée) : emplacement, article, quantité.</summary>
    public async Task<IReadOnlyList<(string Emplacement, string Code, string Designation, decimal Quantite)>> ContenuCaseAsync(string allee, string travee)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var detaille = StockService.ModeDetaille(db);
        var liens = await db.ArticleEmplacements.AsNoTracking().Where(l => l.Emplacement.Allee == allee && l.Emplacement.Travee == travee)
            .Join(db.Articles, l => l.ArticleId, a => a.Id, (l, a) => new { l.Emplacement.Code, l.Emplacement.OrdreParcours, Article = a.Code, a.Designation, l.Quantite, l.Principal, a.StockQte })
            .ToListAsync();
        return liens.OrderBy(l => l.OrdreParcours).ThenBy(l => l.Article)
            .Select(l => (l.Code, l.Article, l.Designation, detaille ? l.Quantite : l.Principal ? l.StockQte : 0m)).ToList();
    }

    /// <summary>Contrôles de docs/09 §5.5.</summary>
    public async Task<IReadOnlyList<ControleRangement>> ControlesAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var reglages = await ReglagesAsync();
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var detaille = reglages.ModeDetaille;
        var resultat = new List<ControleRangement>();

        var sans = await db.Articles.AsNoTracking().Where(a => a.Actif && a.StockQte > 0 && !a.Emplacements.Any(e => e.Principal))
            .Select(a => new { a.Code, a.Designation, a.StockQte }).OrderBy(a => a.Code).ToListAsync();
        resultat.AddRange(sans.Select(a => new ControleRangement(TypeControle.SansEmplacement, a.Code, a.Designation, null, a.StockQte, null,
            "En stock mais sans emplacement principal : le vendeur ne saura pas où le prendre.")));

        var vides = await db.Emplacements.AsNoTracking().Where(e => e.Actif && e.Zone.Vendable && e.Allee != null && !db.ArticleEmplacements.Any(l => l.EmplacementId == e.Id))
            .OrderBy(e => e.OrdreParcours).Select(e => e.Code).Take(500).ToListAsync();
        resultat.AddRange(vides.Select(c => new ControleRangement(TypeControle.EmplacementVide, null, null, c, null, null, "Aucun article rangé ici.")));

        var liens = await db.ArticleEmplacements.AsNoTracking()
            .Join(db.Articles.Where(a => a.Actif), l => l.ArticleId, a => a.Id, (l, a) => new
            {
                l.ArticleId, a.Code, a.Designation, Emplacement = l.Emplacement.Code, l.EmplacementId, ZoneType = l.Emplacement.Zone.Type, l.Quantite, l.Principal, a.StockQte,
            })
            .ToListAsync();
        if (detaille)
        {
            foreach (var g in liens.Where(l => l.Quantite > 0).GroupBy(l => l.ArticleId).Where(g => g.Count() > 1))
                resultat.Add(new ControleRangement(TypeControle.PlusieursEmplacements, g.First().Code, g.First().Designation,
                    string.Join(", ", g.Select(l => $"{l.Emplacement} ({l.Quantite:0.###})")), g.Sum(l => l.Quantite), null, "Le même article est rangé à plusieurs endroits."));
            foreach (var l in liens.Where(l => l.Quantite < 0))
                resultat.Add(new ControleRangement(TypeControle.StockNegatifEmplacement, l.Code, l.Designation, l.Emplacement, l.Quantite, null,
                    "Plus de pièces sorties que rangées ici : faites un inventaire ou un transfert."));
        }

        // Réception, quarantaine, consignes : depuis la dernière entrée à cet endroit.
        var entrees = await db.MouvementsStock.AsNoTracking().Where(m => m.EmplacementDestinationId != null)
            .GroupBy(m => new { m.ArticleId, m.EmplacementDestinationId })
            .Select(g => new { g.Key.ArticleId, g.Key.EmplacementDestinationId, Derniere = g.Max(m => m.DateUtc) }).ToListAsync();
        var dernierMouvement = await db.MouvementsStock.AsNoTracking().GroupBy(m => m.ArticleId)
            .Select(g => new { ArticleId = g.Key, Derniere = g.Max(m => m.DateUtc) }).ToDictionaryAsync(x => x.ArticleId, x => x.Derniere);
        foreach (var l in liens.Where(l => l.ZoneType is TypeZone.Reception or TypeZone.Quarantaine or TypeZone.Consignes))
        {
            if (detaille ? l.Quantite <= 0 : !l.Principal || l.StockQte <= 0) continue;
            var quantite = detaille ? l.Quantite : l.StockQte;
            var depuis = entrees.FirstOrDefault(e => e.ArticleId == l.ArticleId && e.EmplacementDestinationId == l.EmplacementId)?.Derniere
                ?? dernierMouvement.GetValueOrDefault(l.ArticleId);
            if (depuis == default) continue;
            var reception = l.ZoneType == TypeZone.Reception;
            var limite = reception ? reglages.JoursReception : reglages.JoursQuarantaine;
            if ((maintenant - depuis).TotalDays <= limite) continue;
            resultat.Add(new ControleRangement(reception ? TypeControle.EnReceptionTropLongtemps : TypeControle.EnQuarantaineTropLongtemps, l.Code, l.Designation,
                l.Emplacement, quantite, depuis, reception
                    ? $"En réception depuis plus de {limite} jours : à ranger."
                    : $"En {(l.ZoneType == TypeZone.Quarantaine ? "quarantaine" : "consigne")} depuis plus de {limite} jours : à renvoyer au fournisseur."));
        }
        return resultat;
    }

    /// <summary>
    /// Suggestions de placement (docs/09 §6) d'après les 12 derniers mois : classement ABC par nombre de lignes vendues
    /// (A = les 20 % d'articles qui se vendent le plus souvent, B = les 30 % suivants, C = le reste), pièces lourdes.
    /// </summary>
    public async Task<IReadOnlyList<SuggestionRangement>> SuggestionsAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var reglages = await ReglagesAsync();
        var depuis = horloge.GetUtcNow().UtcDateTime.AddMonths(-12);
        var ventes = await db.MouvementsStock.AsNoTracking().Where(m => m.Type == TypeMouvement.Vente && m.DateUtc >= depuis)
            .GroupBy(m => m.ArticleId).Select(g => new { ArticleId = g.Key, Lignes = g.Count() }).ToListAsync();
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif)
            .Select(a => new
            {
                a.Id, a.Code, a.Designation, a.PoidsKg, a.StockQte,
                Principal = a.Emplacements.Where(e => e.Principal).Select(e => new { e.Emplacement.Code, e.Emplacement.Allee, e.Emplacement.Niveau, Zone = e.Emplacement.Zone.Type }).FirstOrDefault(),
            }).ToListAsync();
        var classement = ventes.OrderByDescending(v => v.Lignes).Select(v => v.ArticleId).ToList();
        string Classe(int id)
        {
            var rang = classement.IndexOf(id);
            if (rang < 0) return "C";
            // Arrondi au-dessus : même avec peu d'articles vendus, le premier est toujours en A.
            return rang < Math.Ceiling(classement.Count * 0.2) ? "A" : rang < Math.Ceiling(classement.Count * 0.5) ? "B" : "C";
        }
        var resultat = new List<SuggestionRangement>();
        foreach (var a in articles)
        {
            var classe = Classe(a.Id);
            var p = a.Principal;
            if (classe == "A" && p is not null && p.Zone != TypeZone.Comptoir && !string.Equals(p.Allee, "A", StringComparison.OrdinalIgnoreCase))
                resultat.Add(new SuggestionRangement(a.Code, a.Designation, classe, p.Code, "Se vend très souvent : à rapprocher du comptoir (zone CPT ou allée A)."));
            if (classe == "C" && p?.Zone == TypeZone.Comptoir && a.StockQte > 0)
                resultat.Add(new SuggestionRangement(a.Code, a.Designation, classe, p.Code, "Se vend rarement : peut libérer la place du comptoir (réserve, allée du fond)."));
            if (a.PoidsKg >= reglages.PoidsLourdKg && p is not null && p.Zone != TypeZone.Sol && int.TryParse(p.Niveau, out var niveau) && niveau > 2)
                resultat.Add(new SuggestionRangement(a.Code, a.Designation, classe, p.Code, $"Pièce lourde ({a.PoidsKg:0.#} kg) rangée au niveau {niveau} : à mettre au niveau 1–2 ou au sol."));
        }
        return resultat.OrderBy(s => s.Classe).ThenBy(s => s.Code).ToList();
    }

    /// <summary>
    /// Bon de préparation (docs/09 §4) d'un document de vente : les lignes triées dans l'ordre de passage, avec l'endroit
    /// où prendre chaque pièce (en mode détaillé, tous les emplacements qui en ont).
    /// </summary>
    public async Task<TableauRapport?> BonPreparationAsync(int documentId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.Documents.AsNoTracking().Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Id == documentId);
        if (d is null) return null;
        var detaille = StockService.ModeDetaille(db);
        var ids = d.Lignes.Where(l => l.ArticleId is not null).Select(l => l.ArticleId!.Value).Distinct().ToList();
        var liens = await db.ArticleEmplacements.AsNoTracking().Where(l => ids.Contains(l.ArticleId))
            .Select(l => new { l.ArticleId, l.Emplacement.Code, l.Emplacement.OrdreParcours, l.Principal, l.Quantite }).ToListAsync();
        var lignes = d.Lignes.Select(l =>
        {
            var siens = liens.Where(x => x.ArticleId == l.ArticleId).OrderByDescending(x => x.Principal).ThenBy(x => x.OrdreParcours).ToList();
            var ou = detaille
                ? siens.Where(x => x.Quantite > 0).ToList() is { Count: > 0 } avec ? string.Join(", ", avec.Select(x => $"{x.Code} ({x.Quantite:0.###})")) : siens.FirstOrDefault()?.Code
                : siens.FirstOrDefault(x => x.Principal)?.Code ?? l.Emplacement;
            var ordre = siens.FirstOrDefault(x => !detaille || x.Quantite > 0)?.OrdreParcours ?? siens.FirstOrDefault()?.OrdreParcours ?? int.MaxValue;
            return (Ordre: ordre, Ligne: (IReadOnlyList<object?>)[ou ?? "—", l.Code, l.Designation, l.Reference, l.Quantite, "☐"]);
        }).OrderBy(x => x.Ordre).ThenBy(x => (string)x.Ligne[1]!).Select(x => x.Ligne).ToList();
        return new TableauRapport(TypeRapport.FicheInventaire, $"Bon de préparation {d.Numero ?? "(brouillon)"}", $"{d.ClientNom} — {d.Lignes.Count} ligne(s)",
            [new("Emplacement", FormatValeur.Texte, 30), new("Code", FormatValeur.Texte, 22), new("Désignation", FormatValeur.Texte, 60),
             new("Réf. OE", FormatValeur.Texte, 26), new("Qté", FormatValeur.Quantite, 12), new("Pris", FormatValeur.Texte, 10)],
            lignes, null, "Lignes dans l'ordre de passage dans le magasin : on prend tout en un seul tour.");
    }
}
