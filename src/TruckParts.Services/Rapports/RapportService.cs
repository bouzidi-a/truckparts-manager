using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Achats;
using TruckParts.Services.Securite;
using TruckParts.Services.Ventes;

namespace TruckParts.Services.Rapports;

/// <summary>Les rapports de docs/03 M9.</summary>
public enum TypeRapport
{
    BilanMois,
    VentesParJour,
    VentesParMois,
    VentesParVendeur,
    VentesParClient,
    VentesParFamille,
    VentesParMarqueCamion,
    MargeParArticle,
    MargeParFamille,
    TopArticles,
    StockDormant,
    ValeurStock,
    Ruptures,
    CreancesClients,
    DettesFournisseurs,
    JournalCaisse,
    DepensesParCategorie,
    AchatsParFournisseur,
    EvolutionPrixAchat,
    ChiffreAffairesComptable,

    /// <summary>Pas dans la liste des rapports : la fiche de comptage d'un inventaire, imprimée comme un rapport.</summary>
    FicheInventaire,
}

public enum FormatValeur
{
    Texte,
    Montant,
    Quantite,
    Pourcentage,
    Date,
    Entier,
}

public sealed record ColonneRapport(string Titre, FormatValeur Format = FormatValeur.Texte, double Largeur = 20);

/// <summary>Un rapport prêt à afficher, exporter (Excel) ou imprimer : des colonnes, des lignes, une ligne de total.</summary>
public sealed record TableauRapport(
    TypeRapport Type, string Titre, string Periode, IReadOnlyList<ColonneRapport> Colonnes,
    IReadOnlyList<IReadOnlyList<object?>> Lignes, IReadOnlyList<object?>? Total = null, string? Note = null);

/// <param name="DuUtc">Début (inclus), en UTC ; vide = depuis toujours.</param>
/// <param name="AuUtc">Fin (exclue), en UTC ; vide = jusqu'à maintenant.</param>
/// <param name="Mois">Stock dormant : nombre de mois sans vente.</param>
/// <param name="Texte">Évolution des prix d'achat : code, désignation ou référence de l'article.</param>
public sealed record FiltreRapport(DateTime? DuUtc = null, DateTime? AuUtc = null, int Mois = 6, string? Texte = null, int Maximum = 100);

public sealed record RapportInfo(TypeRapport Type, string Titre, string Groupe, string Description, bool AvecPeriode = true);

/// <summary>Ce que montre l'accueil (docs/03 M9 — tableau de bord).</summary>
public sealed record TableauDeBord(
    decimal CaJour, int VentesJour, decimal CaMois, int VentesMois, decimal? MargeMois, decimal? MargeMoisPct, decimal EncaissementsJour,
    int Ruptures, int SousMinimum, int ClientsAuDelaPlafond, decimal ChequesClientsSemaine, int NombreChequesClients,
    decimal ChequesFournisseursSemaine, decimal Creances, decimal Dettes, decimal? ValeurStock, IReadOnlyList<(DateTime Jour, decimal Ca)> DerniersJours);

/// <summary>
/// Rapports et tableau de bord (docs/03 M9). Les ventes sont les tickets, BL et factures directes validés (ceux qui ont
/// fait sortir le stock), moins les avoirs : une facture de tickets ou de BL ne compte pas deux fois. Le chiffre
/// d'affaires est hors consignes (dépôts remboursables) ; la marge = montant des lignes − coût (PMP au moment de la vente).
/// </summary>
public sealed class RapportService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    TimeProvider horloge)
{
    public static IReadOnlyList<RapportInfo> Catalogue { get; } =
    [
        new(TypeRapport.BilanMois, "Bilan de la période", "Synthèse", "CA, marge, encaissements, dépenses, achats, créances, dettes et valeur du stock."),
        new(TypeRapport.ChiffreAffairesComptable, "Chiffre d'affaires par mois (comptable)", "Synthèse", "Ventes, avoirs, net et encaissements, mois par mois."),
        new(TypeRapport.VentesParJour, "Ventes par jour", "Ventes", "Nombre de ventes, CA et marge de chaque jour."),
        new(TypeRapport.VentesParMois, "Ventes par mois", "Ventes", "Nombre de ventes, CA et marge de chaque mois."),
        new(TypeRapport.VentesParVendeur, "Ventes par vendeur", "Ventes", "Ce que chaque vendeur a vendu."),
        new(TypeRapport.VentesParClient, "Ventes par client", "Ventes", "Les meilleurs clients de la période."),
        new(TypeRapport.VentesParFamille, "Ventes par famille", "Ventes", "Filtration, freinage, embrayage…"),
        new(TypeRapport.VentesParMarqueCamion, "Ventes par marque de camion", "Ventes", "Selon le camion du client indiqué sur la vente."),
        new(TypeRapport.TopArticles, "Meilleurs articles", "Ventes", "Les articles qui font le plus de chiffre (quantité, CA, marge)."),
        new(TypeRapport.MargeParArticle, "Marge par article", "Marges", "Coût, chiffre et marge de chaque article vendu."),
        new(TypeRapport.MargeParFamille, "Marge par famille", "Marges", "Coût, chiffre et marge de chaque famille."),
        new(TypeRapport.ValeurStock, "Valeur et rotation du stock", "Stock", "Valeur au PMP par famille et nombre de rotations sur la période.", AvecPeriode: true),
        new(TypeRapport.StockDormant, "Stock dormant", "Stock", "Articles en stock qui ne se vendent plus : l'argent qui dort en rayon.", AvecPeriode: false),
        new(TypeRapport.Ruptures, "Ruptures et sous-minimum", "Stock", "Articles à zéro ou sous leur stock minimum.", AvecPeriode: false),
        new(TypeRapport.EvolutionPrixAchat, "Évolution des prix d'achat", "Achats", "Chaque prix payé pour un article (tapez son code dans la recherche)."),
        new(TypeRapport.AchatsParFournisseur, "Achats par fournisseur", "Achats", "Réceptions, factures directes et retours de chaque fournisseur."),
        new(TypeRapport.CreancesClients, "Créances clients (ancienneté)", "Comptes", "Ce que chaque client doit, par ancienneté.", AvecPeriode: false),
        new(TypeRapport.DettesFournisseurs, "Dettes fournisseurs", "Comptes", "Ce que le magasin doit à chaque fournisseur.", AvecPeriode: false),
        new(TypeRapport.JournalCaisse, "Journal de caisse", "Trésorerie", "Toutes les entrées et sorties d'espèces."),
        new(TypeRapport.DepensesParCategorie, "Dépenses par catégorie", "Trésorerie", "Loyer, électricité, salaires…"),
    ];

    public bool PeutVoirCouts => session.Peut(Permissions.PrixAchatVoir);

    public async Task<Resultat<TableauRapport>> CalculerAsync(TypeRapport type, FiltreRapport filtre)
    {
        if (!session.Peut(Permissions.RapportsConsulter)) return Resultat<TableauRapport>.Echec("Vous n'avez pas le droit de consulter les rapports.");
        var info = Catalogue.First(c => c.Type == type);
        var couts = PeutVoirCouts;
        if (!couts && type is TypeRapport.MargeParArticle or TypeRapport.MargeParFamille or TypeRapport.ValeurStock or TypeRapport.EvolutionPrixAchat)
            return Resultat<TableauRapport>.Echec("Ce rapport montre les prix d'achat : il faut le droit « Voir les prix d'achat et les marges ».");
        await using var db = await fabrique.CreateDbContextAsync();
        var periode = info.AvecPeriode ? Periode(filtre) : $"au {Date(Maintenant)}";
        var t = type switch
        {
            TypeRapport.BilanMois => await BilanAsync(db, filtre, couts),
            TypeRapport.ChiffreAffairesComptable => await ComptableAsync(db, filtre),
            TypeRapport.VentesParJour => await VentesGroupeesAsync(db, filtre, couts, "Jour", v => Date(v.DateUtc), v => Local(v.DateUtc).Date),
            TypeRapport.VentesParMois => await VentesGroupeesAsync(db, filtre, couts, "Mois", v => Local(v.DateUtc).ToString("MM/yyyy"), v => new DateTime(Local(v.DateUtc).Year, Local(v.DateUtc).Month, 1)),
            TypeRapport.VentesParVendeur => await VentesGroupeesAsync(db, filtre, couts, "Vendeur", v => v.Vendeur, null, parCa: true),
            TypeRapport.VentesParClient => await VentesGroupeesAsync(db, filtre, couts, "Client", v => v.Client, null, parCa: true),
            TypeRapport.VentesParFamille => await VentesGroupeesAsync(db, filtre, couts, "Famille", v => v.Famille, null, parCa: true),
            TypeRapport.VentesParMarqueCamion => await VentesGroupeesAsync(db, filtre, couts, "Marque de camion", v => v.MarqueCamion, null, parCa: true),
            TypeRapport.TopArticles => await ArticlesAsync(db, filtre, couts, top: true),
            TypeRapport.MargeParArticle => await ArticlesAsync(db, filtre, couts, top: false),
            TypeRapport.MargeParFamille => await VentesGroupeesAsync(db, filtre, couts, "Famille", v => v.Famille, null, parCa: true, marge: true),
            TypeRapport.ValeurStock => await ValeurStockAsync(db, filtre),
            TypeRapport.StockDormant => await DormantAsync(db, filtre, couts),
            TypeRapport.Ruptures => await RupturesAsync(db),
            TypeRapport.CreancesClients => await CreancesAsync(db),
            TypeRapport.DettesFournisseurs => await DettesAsync(db),
            TypeRapport.JournalCaisse => await JournalCaisseAsync(db, filtre),
            TypeRapport.DepensesParCategorie => await DepensesAsync(db, filtre),
            TypeRapport.AchatsParFournisseur => await AchatsAsync(db, filtre),
            TypeRapport.EvolutionPrixAchat => await PrixAchatAsync(db, filtre),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
        return Resultat<TableauRapport>.Succes(t with { Type = type, Titre = info.Titre, Periode = periode });
    }

    // ---------- Tableau de bord ----------

    public async Task<TableauDeBord> TableauDeBordAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var maintenant = Maintenant;
        var aujourdhui = Local(maintenant).Date;
        var debutJour = Utc(aujourdhui);
        var debutMois = Utc(new DateTime(aujourdhui.Year, aujourdhui.Month, 1));
        var debut14 = Utc(aujourdhui.AddDays(-13));
        var lignes = await LignesVenduesAsync(db, new FiltreRapport(new[] { debutMois, debut14 }.Min(), null));
        var mois = lignes.Where(l => l.DateUtc >= debutMois).ToList();
        var jour = lignes.Where(l => l.DateUtc >= debutJour).ToList();
        var couts = PeutVoirCouts;
        var caMois = mois.Sum(l => l.Ca);
        var margeMois = mois.Sum(l => l.Marge);

        var encaisse = await db.Reglements.AsNoTracking().Where(r => r.DateUtc >= debutJour && r.Sens > 0).Select(r => r.Montant).ToListAsync();
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif).Select(a => new { a.StockQte, a.StockMin, a.Pmp }).ToListAsync();

        var clients = await db.Clients.AsNoTracking().Where(c => !c.EstComptoir).Select(c => new { c.Id, c.PlafondCredit }).ToListAsync();
        var soldes = await ComptesClients.SoldesAsync(db, clients.Select(c => c.Id).ToList());
        var finSemaine = Utc(aujourdhui.AddDays(7));
        var chequesClients = await db.Reglements.AsNoTracking()
            .Where(r => r.Mode == ModePaiement.Cheque && r.Sens > 0 && r.DateEcheanceUtc >= debutJour && r.DateEcheanceUtc < finSemaine)
            .Select(r => r.Montant).ToListAsync();
        var chequesFournisseurs = await db.ReglementsFournisseurs.AsNoTracking()
            .Where(r => r.Mode == ModePaiement.Cheque && r.Sens > 0 && r.DateEcheanceUtc >= debutJour && r.DateEcheanceUtc < finSemaine)
            .Select(r => r.Montant).ToListAsync();
        var fournisseurs = await db.Fournisseurs.AsNoTracking().Select(f => f.Id).ToListAsync();
        var dettes = await ComptesFournisseurs.SoldesAsync(db, fournisseurs);

        var parJour = Enumerable.Range(0, 14).Select(i => aujourdhui.AddDays(i - 13))
            .Select(j => (j, lignes.Where(l => Local(l.DateUtc).Date == j).Sum(l => l.Ca))).ToList();
        return new TableauDeBord(
            jour.Sum(l => l.Ca), jour.Select(l => l.DocumentId).Distinct().Count(l => l > 0),
            caMois, mois.Select(l => l.DocumentId).Distinct().Count(l => l > 0),
            couts ? margeMois : null, couts && caMois != 0 ? Math.Round(margeMois / caMois * 100, 1) : null,
            encaisse.Sum(),
            articles.Count(a => a.StockQte <= 0), articles.Count(a => a.StockMin > 0 && a.StockQte > 0 && a.StockQte < a.StockMin),
            clients.Count(c => c.PlafondCredit > 0 && soldes.GetValueOrDefault(c.Id) > c.PlafondCredit),
            chequesClients.Sum(), chequesClients.Count, chequesFournisseurs.Sum(),
            soldes.Values.Where(s => s > 0).Sum(), dettes.Values.Where(s => s > 0).Sum(),
            couts ? articles.Where(a => a.StockQte > 0).Sum(a => a.StockQte * a.Pmp) : null, parJour);
    }

    // ---------- Ventes ----------

    /// <summary>Une ligne vendue (ou retournée, en négatif) avec ce qu'il faut pour regrouper.</summary>
    private sealed record LigneVendue(
        int DocumentId, DateTime DateUtc, int? ArticleId, string Code, string Designation, decimal Quantite, decimal Ca, decimal Cout,
        string Vendeur, string Client, string Famille, string MarqueCamion, bool Avoir)
    {
        public decimal Marge => Ca - Cout;
    }

    private async Task<List<LigneVendue>> LignesVenduesAsync(TruckPartsDbContext db, FiltreRapport filtre)
    {
        var docs = db.Documents.AsNoTracking().Where(d => d.Statut == StatutDocument.Valide && d.DateUtc != null
            && (d.Type == TypeDocument.Avoir || (d.MouvementeStock && (d.Type == TypeDocument.Ticket || d.Type == TypeDocument.BonLivraison || d.Type == TypeDocument.Facture))));
        if (filtre.DuUtc is { } du) docs = docs.Where(d => d.DateUtc >= du);
        if (filtre.AuUtc is { } au) docs = docs.Where(d => d.DateUtc < au);
        var lignes = await db.LignesDocuments.AsNoTracking().Join(docs, l => l.DocumentId, d => d.Id, (l, d) => new
        {
            DocumentId = d.Id, DateUtc = d.DateUtc!.Value, d.Type, d.NomUtilisateur, d.ClientNom, d.VehiculeClientId,
            l.ArticleId, l.Code, l.Designation, l.Quantite, l.Total, l.CoutUnitaire,
        }).ToListAsync();

        var articleIds = lignes.Where(l => l.ArticleId is not null).Select(l => l.ArticleId!.Value).Distinct().ToList();
        var familles = await db.Articles.AsNoTracking().Where(a => articleIds.Contains(a.Id))
            .Select(a => new { a.Id, Famille = a.Famille == null ? null : a.Famille.Parent != null ? a.Famille.Parent.Nom : a.Famille.Nom })
            .ToDictionaryAsync(a => a.Id, a => a.Famille);
        var vehiculeIds = lignes.Where(l => l.VehiculeClientId is not null).Select(l => l.VehiculeClientId!.Value).Distinct().ToList();
        var marques = await db.VehiculesClients.AsNoTracking().Where(v => vehiculeIds.Contains(v.Id))
            .Select(v => new { v.Id, Marque = v.ModeleVehicule == null ? null : v.ModeleVehicule.MarqueVehicule.Nom })
            .ToDictionaryAsync(v => v.Id, v => v.Marque);

        return lignes.Select(l =>
        {
            var signe = l.Type == TypeDocument.Avoir ? -1 : 1;
            return new LigneVendue(l.DocumentId * signe, l.DateUtc, l.ArticleId, l.Code, l.Designation, signe * l.Quantite, signe * l.Total,
                signe * Math.Round(l.Quantite * l.CoutUnitaire, 2, MidpointRounding.AwayFromZero), l.NomUtilisateur, l.ClientNom,
                (l.ArticleId is { } a ? familles.GetValueOrDefault(a) : null) ?? "Sans famille",
                (l.VehiculeClientId is { } v ? marques.GetValueOrDefault(v) : null) ?? "Camion non indiqué", l.Type == TypeDocument.Avoir);
        }).ToList();
    }

    private async Task<TableauRapport> VentesGroupeesAsync(TruckPartsDbContext db, FiltreRapport filtre, bool couts, string titre,
        Func<LigneVendue, string> libelle, Func<LigneVendue, DateTime>? tri, bool parCa = false, bool marge = false)
    {
        var lignes = await LignesVenduesAsync(db, filtre);
        var groupes = lignes.GroupBy(libelle).Select(g => new
        {
            Libelle = g.Key, Tri = tri is null ? DateTime.MinValue : g.Min(tri), Ventes = g.Where(l => !l.Avoir).Select(l => l.DocumentId).Distinct().Count(),
            Quantite = g.Sum(l => l.Quantite), Ca = g.Sum(l => l.Ca), Cout = g.Sum(l => l.Cout),
        });
        groupes = parCa ? groupes.OrderByDescending(g => g.Ca) : groupes.OrderBy(g => g.Tri);
        var liste = groupes.ToList();
        var colonnes = new List<ColonneRapport> { new(titre, FormatValeur.Texte, 50), new("Ventes", FormatValeur.Entier, 15) };
        if (marge || titre == "Famille") colonnes.Add(new("Quantité", FormatValeur.Quantite, 15));
        colonnes.Add(new("Chiffre d'affaires", FormatValeur.Montant, 25));
        if (couts) colonnes.AddRange([new("Coût", FormatValeur.Montant, 25), new("Marge", FormatValeur.Montant, 25), new("Marge %", FormatValeur.Pourcentage, 15)]);
        colonnes.Add(new("Part du CA", FormatValeur.Pourcentage, 15));
        var totalCa = liste.Sum(g => g.Ca);
        var rangees = liste.Select(g =>
        {
            var r = new List<object?> { g.Libelle, g.Ventes };
            if (marge || titre == "Famille") r.Add(g.Quantite);
            r.Add(g.Ca);
            if (couts) r.AddRange([g.Cout, g.Ca - g.Cout, Pct(g.Ca - g.Cout, g.Ca)]);
            r.Add(Pct(g.Ca, totalCa));
            return (IReadOnlyList<object?>)r;
        }).ToList();
        var total = new List<object?> { "TOTAL", lignes.Where(l => !l.Avoir).Select(l => l.DocumentId).Distinct().Count() };
        if (marge || titre == "Famille") total.Add(liste.Sum(g => g.Quantite));
        total.Add(totalCa);
        if (couts) total.AddRange([liste.Sum(g => g.Cout), liste.Sum(g => g.Ca - g.Cout), Pct(liste.Sum(g => g.Ca - g.Cout), totalCa)]);
        total.Add(totalCa == 0 ? null : 100m);
        return new TableauRapport(default, "", "", colonnes, rangees, total,
            titre == "Marque de camion" ? "Seules les ventes où le camion du client a été choisi ont une marque." : null);
    }

    private async Task<TableauRapport> ArticlesAsync(TruckPartsDbContext db, FiltreRapport filtre, bool couts, bool top)
    {
        var lignes = (await LignesVenduesAsync(db, filtre)).Where(l => l.ArticleId is not null).ToList();
        var groupes = lignes.GroupBy(l => l.ArticleId!.Value).Select(g => new
        {
            g.First().Code, g.First().Designation, g.First().Famille, Quantite = g.Sum(l => l.Quantite), Ca = g.Sum(l => l.Ca), Cout = g.Sum(l => l.Cout),
            Ventes = g.Where(l => !l.Avoir).Select(l => l.DocumentId).Distinct().Count(),
        }).OrderByDescending(g => g.Ca).ToList();
        if (top) groupes = groupes.Take(Math.Clamp(filtre.Maximum, 10, 1000)).ToList();
        var colonnes = new List<ColonneRapport>
        {
            new("Code", FormatValeur.Texte, 18), new("Désignation", FormatValeur.Texte, 45), new("Famille", FormatValeur.Texte, 22),
            new("Ventes", FormatValeur.Entier, 12), new("Quantité", FormatValeur.Quantite, 14), new("Chiffre d'affaires", FormatValeur.Montant, 22),
        };
        if (couts) colonnes.AddRange([new("Coût", FormatValeur.Montant, 20), new("Marge", FormatValeur.Montant, 20), new("Marge %", FormatValeur.Pourcentage, 12)]);
        var rangees = groupes.Select(g =>
        {
            var r = new List<object?> { g.Code, g.Designation, g.Famille, g.Ventes, g.Quantite, g.Ca };
            if (couts) r.AddRange([g.Cout, g.Ca - g.Cout, Pct(g.Ca - g.Cout, g.Ca)]);
            return (IReadOnlyList<object?>)r;
        }).ToList();
        var total = new List<object?> { "TOTAL", $"{groupes.Count} articles", null, null, groupes.Sum(g => g.Quantite), groupes.Sum(g => g.Ca) };
        if (couts) total.AddRange([groupes.Sum(g => g.Cout), groupes.Sum(g => g.Ca - g.Cout), Pct(groupes.Sum(g => g.Ca - g.Cout), groupes.Sum(g => g.Ca))]);
        return new TableauRapport(default, "", "", colonnes, rangees, total, top ? $"Les {groupes.Count} premiers articles par chiffre d'affaires." : null);
    }

    // ---------- Stock ----------

    private async Task<TableauRapport> ValeurStockAsync(TruckPartsDbContext db, FiltreRapport filtre)
    {
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif)
            .Select(a => new { a.Id, a.StockQte, a.Pmp, Famille = a.Famille == null ? null : a.Famille.Parent != null ? a.Famille.Parent.Nom : a.Famille.Nom })
            .ToListAsync();
        var ventes = await LignesVenduesAsync(db, filtre);
        var coutVentes = ventes.Where(l => l.ArticleId is not null).GroupBy(l => l.ArticleId!.Value).ToDictionary(g => g.Key, g => g.Sum(l => l.Cout));
        var groupes = articles.GroupBy(a => a.Famille ?? "Sans famille").Select(g => new
        {
            Famille = g.Key, Articles = g.Count(a => a.StockQte > 0), Quantite = g.Where(a => a.StockQte > 0).Sum(a => a.StockQte),
            Valeur = Math.Round(g.Where(a => a.StockQte > 0).Sum(a => a.StockQte * a.Pmp), 2), CoutVentes = g.Sum(a => coutVentes.GetValueOrDefault(a.Id)),
        }).OrderByDescending(g => g.Valeur).ToList();
        var total = groupes.Sum(g => g.Valeur);
        return new TableauRapport(default, "", "",
            [new("Famille", FormatValeur.Texte, 40), new("Articles en stock", FormatValeur.Entier, 18), new("Quantité", FormatValeur.Quantite, 16),
             new("Valeur au PMP", FormatValeur.Montant, 24), new("Part", FormatValeur.Pourcentage, 12), new("Coût des ventes (période)", FormatValeur.Montant, 24),
             new("Rotations", FormatValeur.Quantite, 14)],
            groupes.Select(g => (IReadOnlyList<object?>)[g.Famille, g.Articles, g.Quantite, g.Valeur, Pct(g.Valeur, total), g.CoutVentes,
                g.Valeur > 0 ? Math.Round(g.CoutVentes / g.Valeur, 2) : null]).ToList(),
            ["TOTAL", groupes.Sum(g => g.Articles), groupes.Sum(g => g.Quantite), total, total == 0 ? null : 100m, groupes.Sum(g => g.CoutVentes),
             total > 0 ? Math.Round(groupes.Sum(g => g.CoutVentes) / total, 2) : null],
            "Rotations = coût des ventes de la période ÷ valeur du stock d'aujourd'hui (plus c'est haut, plus le stock tourne).");
    }

    private async Task<TableauRapport> DormantAsync(TruckPartsDbContext db, FiltreRapport filtre, bool couts)
    {
        var mois = Math.Clamp(filtre.Mois, 1, 60);
        var limite = Maintenant.AddMonths(-mois);
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif && a.StockQte > 0)
            .Select(a => new { a.Id, a.Code, a.Designation, a.StockQte, a.Pmp, Emplacement = a.Emplacements.Where(e => e.Principal).Select(e => e.Emplacement.Code).FirstOrDefault() })
            .ToListAsync();
        var dernieres = await db.MouvementsStock.AsNoTracking().Where(m => m.Type == TypeMouvement.Vente)
            .GroupBy(m => m.ArticleId).Select(g => new { ArticleId = g.Key, Derniere = g.Max(m => m.DateUtc) }).ToDictionaryAsync(x => x.ArticleId, x => x.Derniere);
        var entrees = await db.MouvementsStock.AsNoTracking().Where(m => m.Quantite > 0)
            .GroupBy(m => m.ArticleId).Select(g => new { ArticleId = g.Key, Premiere = g.Min(m => m.DateUtc) }).ToDictionaryAsync(x => x.ArticleId, x => x.Premiere);
        var dormants = articles
            .Where(a => dernieres.TryGetValue(a.Id, out var d) ? d < limite : entrees.GetValueOrDefault(a.Id, DateTime.MinValue) < limite)
            .Select(a => new { a, Derniere = dernieres.TryGetValue(a.Id, out var d) ? d : (DateTime?)null, Valeur = Math.Round(a.StockQte * a.Pmp, 2) })
            .OrderByDescending(x => x.Valeur).ThenBy(x => x.a.Code).ToList();
        var colonnes = new List<ColonneRapport>
        {
            new("Code", FormatValeur.Texte, 18), new("Désignation", FormatValeur.Texte, 45), new("Emplacement", FormatValeur.Texte, 16),
            new("Stock", FormatValeur.Quantite, 12), new("Dernière vente", FormatValeur.Date, 18),
        };
        if (couts) colonnes.Add(new("Valeur au PMP", FormatValeur.Montant, 22));
        var rangees = dormants.Select(x =>
        {
            var r = new List<object?> { x.a.Code, x.a.Designation, x.a.Emplacement, x.a.StockQte, x.Derniere };
            if (couts) r.Add(x.Valeur);
            return (IReadOnlyList<object?>)r;
        }).ToList();
        var total = new List<object?> { "TOTAL", $"{dormants.Count} articles", null, dormants.Sum(x => x.a.StockQte), null };
        if (couts) total.Add(dormants.Sum(x => x.Valeur));
        return new TableauRapport(default, "", "", colonnes, rangees, total, $"Articles en stock sans vente depuis {mois} mois (ou jamais vendus et entrés avant).");
    }

    private static async Task<TableauRapport> RupturesAsync(TruckPartsDbContext db)
    {
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif && (a.StockQte <= 0 || (a.StockMin > 0 && a.StockQte < a.StockMin)))
            .Select(a => new { a.Id, a.Code, a.Designation, a.StockQte, a.StockMin, a.StockMax }).OrderBy(a => a.StockQte).ThenBy(a => a.Code).ToListAsync();
        var commandees = await db.LignesAchats.AsNoTracking()
            .Join(db.DocumentsAchats.Where(c => c.Type == TypeAchat.Commande && c.Statut == StatutAchat.Valide && !c.Cloturee), l => l.DocumentId, c => c.Id, (l, _) => l)
            .Where(l => l.ArticleId != null).Select(l => l.ArticleId!.Value).Distinct().ToListAsync();
        return new TableauRapport(default, "", "",
            [new("Code", FormatValeur.Texte, 18), new("Désignation", FormatValeur.Texte, 50), new("Stock", FormatValeur.Quantite, 12),
             new("Minimum", FormatValeur.Quantite, 12), new("Maximum", FormatValeur.Quantite, 12), new("État", FormatValeur.Texte, 18), new("En commande", FormatValeur.Texte, 14)],
            articles.Select(a => (IReadOnlyList<object?>)[a.Code, a.Designation, a.StockQte, a.StockMin, a.StockMax,
                a.StockQte <= 0 ? "Rupture" : "Sous le minimum", commandees.Contains(a.Id) ? "oui" : ""]).ToList(),
            ["TOTAL", $"{articles.Count(a => a.StockQte <= 0)} en rupture, {articles.Count(a => a.StockQte > 0)} sous le minimum", null, null, null, null, null]);
    }

    // ---------- Comptes ----------

    private async Task<TableauRapport> CreancesAsync(TruckPartsDbContext db)
    {
        var clients = await db.Clients.AsNoTracking().Where(c => !c.EstComptoir)
            .Select(c => new { c.Id, c.Code, c.Nom, c.Telephone, c.PlafondCredit, c.SoldeInitial }).ToListAsync();
        var soldes = await ComptesClients.SoldesAsync(db, clients.Select(c => c.Id).ToList());
        var ouverts = await db.Documents.AsNoTracking().Where(d => d.Statut == StatutDocument.Valide && d.SensSolde > 0)
            .Select(d => new { d.Id, d.ClientId, d.DateUtc, d.NetAPayer }).ToListAsync();
        var payes = await ComptesClients.PayesAsync(db, ouverts.Select(d => d.Id).ToList());
        var maintenant = Maintenant;
        var rangees = new List<IReadOnlyList<object?>>();
        decimal t0 = 0, t30 = 0, t60 = 0, t90 = 0, tTotal = 0;
        foreach (var c in clients.Where(c => soldes.GetValueOrDefault(c.Id) > 0).OrderByDescending(c => soldes[c.Id]))
        {
            // Ancienneté : ce qui reste dû sur chaque document (0–30, 31–60, 61–90, + 90 jours) ; le solde initial est le plus ancien.
            var tranches = new decimal[] { 0, 0, 0, Math.Max(c.SoldeInitial, 0) };
            foreach (var d in ouverts.Where(d => d.ClientId == c.Id))
            {
                var reste = d.NetAPayer - Math.Abs(payes.GetValueOrDefault(d.Id));
                if (reste <= 0) continue;
                var jours = (maintenant - (d.DateUtc ?? maintenant)).TotalDays;
                tranches[jours <= 30 ? 0 : jours <= 60 ? 1 : jours <= 90 ? 2 : 3] += reste;
            }
            var solde = soldes[c.Id];
            // Les avoirs et acomptes (non affectés) réduisent d'abord les plus anciennes sommes.
            var surplus = tranches.Sum() - solde;
            for (var i = 3; i >= 0 && surplus > 0; i--)
            {
                var retire = Math.Min(tranches[i], surplus);
                tranches[i] -= retire;
                surplus -= retire;
            }
            rangees.Add([c.Code, c.Nom, c.Telephone, solde, tranches[0], tranches[1], tranches[2], tranches[3], c.PlafondCredit > 0 && solde > c.PlafondCredit ? "dépassé" : ""]);
            t0 += tranches[0]; t30 += tranches[1]; t60 += tranches[2]; t90 += tranches[3]; tTotal += solde;
        }
        return new TableauRapport(default, "", "",
            [new("Code", FormatValeur.Texte, 14), new("Client", FormatValeur.Texte, 40), new("Téléphone", FormatValeur.Texte, 16), new("Doit", FormatValeur.Montant, 20),
             new("0–30 j", FormatValeur.Montant, 18), new("31–60 j", FormatValeur.Montant, 18), new("61–90 j", FormatValeur.Montant, 18), new("+ 90 j", FormatValeur.Montant, 18),
             new("Plafond", FormatValeur.Texte, 12)],
            rangees, ["TOTAL", $"{rangees.Count} clients", null, tTotal, t0, t30, t60, t90, null]);
    }

    private static async Task<TableauRapport> DettesAsync(TruckPartsDbContext db)
    {
        var fournisseurs = await db.Fournisseurs.AsNoTracking().Select(f => new { f.Id, f.Code, f.Nom, f.Telephone, f.EstImport }).ToListAsync();
        var soldes = await ComptesFournisseurs.SoldesAsync(db, fournisseurs.Select(f => f.Id).ToList());
        var echeances = await db.DocumentsAchats.AsNoTracking()
            .Where(d => d.Statut == StatutAchat.Valide && d.SensSolde > 0 && d.DateEcheanceUtc != null)
            .Select(d => new { d.Id, FournisseurId = d.FournisseurId!.Value, d.DateEcheanceUtc, d.Montant }).ToListAsync();
        var payes = await ComptesFournisseurs.PayesAsync(db, echeances.Select(e => e.Id).ToList());
        var liste = fournisseurs.Where(f => soldes.GetValueOrDefault(f.Id) != 0).OrderByDescending(f => soldes[f.Id]).ToList();
        return new TableauRapport(default, "", "",
            [new("Code", FormatValeur.Texte, 14), new("Fournisseur", FormatValeur.Texte, 40), new("Téléphone", FormatValeur.Texte, 16),
             new("Origine", FormatValeur.Texte, 10), new("On lui doit", FormatValeur.Montant, 22), new("Prochaine échéance", FormatValeur.Date, 18)],
            liste.Select(f => (IReadOnlyList<object?>)[f.Code, f.Nom, f.Telephone, f.EstImport ? "Import" : "Local", soldes[f.Id],
                echeances.Where(e => e.FournisseurId == f.Id && e.Montant - Math.Abs(payes.GetValueOrDefault(e.Id)) > 0).Min(e => e.DateEcheanceUtc)]).ToList(),
            ["TOTAL", $"{liste.Count} fournisseurs", null, null, liste.Sum(f => soldes[f.Id]), null],
            "Négatif : c'est le fournisseur qui doit au magasin (retours, avances).");
    }

    // ---------- Trésorerie ----------

    private async Task<TableauRapport> JournalCaisseAsync(TruckPartsDbContext db, FiltreRapport filtre)
    {
        var du = filtre.DuUtc ?? DateTime.MinValue;
        var au = filtre.AuUtc ?? DateTime.MaxValue;
        var clients = await db.Reglements.AsNoTracking().Where(r => r.Mode == ModePaiement.Especes && r.DateUtc >= du && r.DateUtc < au)
            .Select(r => new { r.DateUtc, r.Numero, Nom = r.Client.Nom, r.Sens, r.Montant, r.NomUtilisateur }).ToListAsync();
        var fournisseurs = await db.ReglementsFournisseurs.AsNoTracking().Where(r => r.Mode == ModePaiement.Especes && r.DateUtc >= du && r.DateUtc < au)
            .Select(r => new { r.DateUtc, r.Numero, Nom = r.Fournisseur.Nom, r.Sens, r.Montant, r.NomUtilisateur }).ToListAsync();
        var depenses = await db.Depenses.AsNoTracking().Where(d => d.Mode == ModePaiement.Especes && d.DateUtc >= du && d.DateUtc < au)
            .Select(d => new { d.DateUtc, d.Categorie, d.Note, d.Montant, d.NomUtilisateur }).ToListAsync();
        var sessions = await db.SessionsCaisse.AsNoTracking().Where(s => s.OuvertureUtc >= du && s.OuvertureUtc < au)
            .Select(s => new { s.OuvertureUtc, s.ClotureUtc, s.FondInitial, s.Ecart, s.NumeroZ, s.NomUtilisateur }).ToListAsync();

        var mouvements = clients.Select(r => (r.DateUtc, Piece: r.Numero, Libelle: (r.Sens > 0 ? "Encaissement " : "Remboursement ") + r.Nom,
                Entree: r.Sens > 0 ? r.Montant : 0m, Sortie: r.Sens < 0 ? r.Montant : 0m, r.NomUtilisateur))
            .Concat(fournisseurs.Select(r => (r.DateUtc, Piece: r.Numero, Libelle: (r.Sens > 0 ? "Paiement fournisseur " : "Remboursement fournisseur ") + r.Nom,
                Entree: r.Sens < 0 ? r.Montant : 0m, Sortie: r.Sens > 0 ? r.Montant : 0m, r.NomUtilisateur)))
            .Concat(depenses.Select(d => (d.DateUtc, Piece: "", Libelle: "Dépense " + d.Categorie + (string.IsNullOrWhiteSpace(d.Note) ? "" : " — " + d.Note),
                Entree: 0m, Sortie: d.Montant, d.NomUtilisateur)))
            .Concat(sessions.Select(s => (DateUtc: s.OuvertureUtc, Piece: "", Libelle: $"Ouverture de caisse (fond {Texte(s.FondInitial)})", Entree: 0m, Sortie: 0m, s.NomUtilisateur)))
            .Concat(sessions.Where(s => s.ClotureUtc is not null).Select(s => (DateUtc: s.ClotureUtc!.Value, Piece: s.NumeroZ ?? "",
                Libelle: $"Clôture, écart {Texte(s.Ecart ?? 0)}", Entree: 0m, Sortie: 0m, s.NomUtilisateur)))
            .OrderBy(m => m.DateUtc).ToList();
        return new TableauRapport(default, "", "",
            [new("Date", FormatValeur.Date, 18), new("Pièce", FormatValeur.Texte, 18), new("Libellé", FormatValeur.Texte, 55),
             new("Entrée", FormatValeur.Montant, 20), new("Sortie", FormatValeur.Montant, 20), new("Par", FormatValeur.Texte, 14)],
            mouvements.Select(m => (IReadOnlyList<object?>)[m.DateUtc, m.Piece, m.Libelle, m.Entree == 0 ? null : m.Entree, m.Sortie == 0 ? null : m.Sortie, m.NomUtilisateur]).ToList(),
            ["TOTAL", null, $"Solde de la période : {Texte(mouvements.Sum(m => m.Entree - m.Sortie))}", mouvements.Sum(m => m.Entree), mouvements.Sum(m => m.Sortie), null],
            "Espèces seulement (les chèques, virements et cartes ne passent pas par la caisse).");
    }

    private static async Task<TableauRapport> DepensesAsync(TruckPartsDbContext db, FiltreRapport filtre)
    {
        var requete = db.Depenses.AsNoTracking();
        if (filtre.DuUtc is { } du) requete = requete.Where(d => d.DateUtc >= du);
        if (filtre.AuUtc is { } au) requete = requete.Where(d => d.DateUtc < au);
        var depenses = await requete.Select(d => new { d.Categorie, d.Montant }).ToListAsync();
        var groupes = depenses.GroupBy(d => d.Categorie).Select(g => new { Categorie = g.Key, Nombre = g.Count(), Montant = g.Sum(d => d.Montant) })
            .OrderByDescending(g => g.Montant).ToList();
        var total = groupes.Sum(g => g.Montant);
        return new TableauRapport(default, "", "",
            [new("Catégorie", FormatValeur.Texte, 40), new("Nombre", FormatValeur.Entier, 14), new("Montant", FormatValeur.Montant, 22), new("Part", FormatValeur.Pourcentage, 12)],
            groupes.Select(g => (IReadOnlyList<object?>)[g.Categorie, g.Nombre, g.Montant, Pct(g.Montant, total)]).ToList(),
            ["TOTAL", groupes.Sum(g => g.Nombre), total, total == 0 ? null : 100m]);
    }

    // ---------- Achats ----------

    private async Task<TableauRapport> AchatsAsync(TruckPartsDbContext db, FiltreRapport filtre)
    {
        var requete = db.DocumentsAchats.AsNoTracking().Where(d => d.Statut == StatutAchat.Valide && d.SensSolde != 0 && d.FournisseurId != null);
        if (filtre.DuUtc is { } du) requete = requete.Where(d => d.DateUtc >= du);
        if (filtre.AuUtc is { } au) requete = requete.Where(d => d.DateUtc < au);
        var docs = await requete.Select(d => new { d.FournisseurNom, d.SensSolde, d.TotalMarchandise, d.TotalFrais, d.Montant }).ToListAsync();
        var groupes = docs.GroupBy(d => d.FournisseurNom).Select(g => new
        {
            Nom = g.Key, Receptions = g.Count(d => d.SensSolde > 0), Marchandise = g.Where(d => d.SensSolde > 0).Sum(d => d.TotalMarchandise),
            Frais = g.Where(d => d.SensSolde > 0).Sum(d => d.TotalFrais), Retours = g.Where(d => d.SensSolde < 0).Sum(d => d.Montant),
        }).Select(g => new { g.Nom, g.Receptions, g.Marchandise, g.Frais, g.Retours, Net = g.Marchandise + g.Frais - g.Retours })
        .OrderByDescending(g => g.Net).ToList();
        var total = groupes.Sum(g => g.Net);
        return new TableauRapport(default, "", "",
            [new("Fournisseur", FormatValeur.Texte, 40), new("Réceptions", FormatValeur.Entier, 14), new("Marchandise", FormatValeur.Montant, 22),
             new("Frais d'approche", FormatValeur.Montant, 20), new("Retours", FormatValeur.Montant, 20), new("Coût net", FormatValeur.Montant, 22), new("Part", FormatValeur.Pourcentage, 12)],
            groupes.Select(g => (IReadOnlyList<object?>)[g.Nom, g.Receptions, g.Marchandise, g.Frais, g.Retours, g.Net, Pct(g.Net, total)]).ToList(),
            ["TOTAL", groupes.Sum(g => g.Receptions), groupes.Sum(g => g.Marchandise), groupes.Sum(g => g.Frais), groupes.Sum(g => g.Retours), total, total == 0 ? null : 100m]);
    }

    private static async Task<TableauRapport> PrixAchatAsync(TruckPartsDbContext db, FiltreRapport filtre)
    {
        var requete = db.LignesAchats.AsNoTracking().Where(l => l.ArticleId != null)
            .Join(db.DocumentsAchats.Where(d => d.Statut == StatutAchat.Valide && d.MouvementeStock && (d.Type == TypeAchat.Reception || d.Type == TypeAchat.Facture)),
                l => l.DocumentId, d => d.Id, (l, d) => new { l, d });
        if (filtre.DuUtc is { } du) requete = requete.Where(x => x.d.DateUtc >= du);
        if (filtre.AuUtc is { } au) requete = requete.Where(x => x.d.DateUtc < au);
        if (!string.IsNullOrWhiteSpace(filtre.Texte))
        {
            var cle = Normalisation.Reference(filtre.Texte);
            var texte = Normalisation.Texte(filtre.Texte);
            var ids = db.Articles.Where(a => (cle.Length > 0 && a.CodeNormalise.Contains(cle)) || a.DesignationRecherche.Contains(texte)
                || a.References.Any(r => cle.Length > 0 && r.NumeroNormalise.Contains(cle))).Select(a => a.Id);
            requete = requete.Where(x => ids.Contains(x.l.ArticleId!.Value));
        }
        var lignes = await requete.OrderBy(x => x.l.Code).ThenBy(x => x.d.DateUtc).Take(5000)
            .Select(x => new { x.l.ArticleId, x.l.Code, x.l.Designation, x.d.DateUtc, x.d.Numero, x.d.FournisseurNom, x.d.Devise, x.l.PrixUnitaire, x.l.RemisePct, x.l.Quantite, x.l.CoutUnitaire })
            .ToListAsync();
        var rangees = new List<IReadOnlyList<object?>>();
        foreach (var g in lignes.GroupBy(l => l.ArticleId))
        {
            decimal? precedent = null;
            foreach (var l in g)
            {
                rangees.Add([l.Code, l.Designation, l.DateUtc, l.Numero, l.FournisseurNom, l.Quantite,
                    $"{l.PrixUnitaire * (1 - l.RemisePct / 100m):#,0.00} {l.Devise}", l.CoutUnitaire, precedent is { } p && p != 0 ? Pct(l.CoutUnitaire - p, p) : null]);
                precedent = l.CoutUnitaire;
            }
        }
        return new TableauRapport(default, "", "",
            [new("Code", FormatValeur.Texte, 16), new("Désignation", FormatValeur.Texte, 40), new("Date", FormatValeur.Date, 16), new("Réception", FormatValeur.Texte, 18),
             new("Fournisseur", FormatValeur.Texte, 30), new("Quantité", FormatValeur.Quantite, 12), new("Prix payé", FormatValeur.Texte, 18),
             new("Coût de revient", FormatValeur.Montant, 18), new("Variation", FormatValeur.Pourcentage, 12)],
            rangees, null, "Coût de revient = prix net × taux de change + frais d'approche ; variation par rapport à l'achat précédent du même article.");
    }

    // ---------- Synthèse ----------

    private async Task<TableauRapport> BilanAsync(TruckPartsDbContext db, FiltreRapport filtre, bool couts)
    {
        var ventes = await LignesVenduesAsync(db, filtre);
        var ca = ventes.Sum(l => l.Ca);
        var cout = ventes.Sum(l => l.Cout);
        var du = filtre.DuUtc ?? DateTime.MinValue;
        var au = filtre.AuUtc ?? DateTime.MaxValue;
        var encaisse = await db.Reglements.AsNoTracking().Where(r => r.DateUtc >= du && r.DateUtc < au).Select(r => new { r.Sens, r.Montant }).ToListAsync();
        var depenses = await db.Depenses.AsNoTracking().Where(d => d.DateUtc >= du && d.DateUtc < au).Select(d => d.Montant).ToListAsync();
        var achats = await db.DocumentsAchats.AsNoTracking().Where(d => d.Statut == StatutAchat.Valide && d.SensSolde != 0 && d.DateUtc >= du && d.DateUtc < au)
            .Select(d => new { d.SensSolde, d.TotalMarchandise, d.TotalFrais, d.Montant }).ToListAsync();
        var payeFournisseurs = await db.ReglementsFournisseurs.AsNoTracking().Where(r => r.DateUtc >= du && r.DateUtc < au).Select(r => new { r.Sens, r.Montant }).ToListAsync();
        var clients = await db.Clients.AsNoTracking().Select(c => c.Id).ToListAsync();
        var creances = (await ComptesClients.SoldesAsync(db, clients)).Values.Where(s => s > 0).Sum();
        var fournisseurs = await db.Fournisseurs.AsNoTracking().Select(f => f.Id).ToListAsync();
        var dettes = (await ComptesFournisseurs.SoldesAsync(db, fournisseurs)).Values.Where(s => s > 0).Sum();
        var stock = await db.Articles.AsNoTracking().Where(a => a.Actif && a.StockQte > 0).Select(a => new { a.StockQte, a.Pmp }).ToListAsync();

        var rangees = new List<IReadOnlyList<object?>>
        {
            Ligne("Ventes", "Chiffre d'affaires (hors consignes)", ca),
            Ligne("Ventes", "Nombre de ventes", ventes.Where(l => !l.Avoir).Select(l => l.DocumentId).Distinct().Count()),
            Ligne("Ventes", "Avoirs (retours clients)", -ventes.Where(l => l.Avoir).Sum(l => l.Ca)),
        };
        if (couts)
        {
            rangees.Add(Ligne("Marge", "Coût des pièces vendues", cout));
            rangees.Add(Ligne("Marge", "Marge brute", ca - cout));
            rangees.Add(Ligne("Marge", "Taux de marge", ca == 0 ? null : $"{Pct(ca - cout, ca):0.0} %"));
        }
        rangees.Add(Ligne("Trésorerie", "Encaissé des clients", encaisse.Where(r => r.Sens > 0).Sum(r => r.Montant)));
        rangees.Add(Ligne("Trésorerie", "Remboursé aux clients", encaisse.Where(r => r.Sens < 0).Sum(r => r.Montant)));
        rangees.Add(Ligne("Trésorerie", "Dépenses", depenses.Sum()));
        rangees.Add(Ligne("Trésorerie", "Payé aux fournisseurs", payeFournisseurs.Sum(r => r.Sens * r.Montant)));
        rangees.Add(Ligne("Achats", "Achats reçus (marchandise)", achats.Where(a => a.SensSolde > 0).Sum(a => a.TotalMarchandise)));
        rangees.Add(Ligne("Achats", "Frais d'approche", achats.Where(a => a.SensSolde > 0).Sum(a => a.TotalFrais)));
        rangees.Add(Ligne("Achats", "Retours aux fournisseurs", achats.Where(a => a.SensSolde < 0).Sum(a => a.Montant)));
        rangees.Add(Ligne("Aujourd'hui", "Créances clients (ce qu'on nous doit)", creances));
        rangees.Add(Ligne("Aujourd'hui", "Dettes fournisseurs (ce qu'on doit)", dettes));
        if (couts) rangees.Add(Ligne("Aujourd'hui", "Valeur du stock au PMP", Math.Round(stock.Sum(a => a.StockQte * a.Pmp), 2)));
        return new TableauRapport(default, "", "", [new("Rubrique", FormatValeur.Texte, 20), new("", FormatValeur.Texte, 55), new("Montant", FormatValeur.Montant, 25)], rangees,
            null, "Les lignes « Aujourd'hui » sont la situation au moment du rapport, pas à la fin de la période.");

        static IReadOnlyList<object?> Ligne(string rubrique, string libelle, object? valeur) => [rubrique, libelle, valeur];
    }

    private async Task<TableauRapport> ComptableAsync(TruckPartsDbContext db, FiltreRapport filtre)
    {
        var ventes = await LignesVenduesAsync(db, filtre);
        var du = filtre.DuUtc ?? DateTime.MinValue;
        var au = filtre.AuUtc ?? DateTime.MaxValue;
        var encaisse = await db.Reglements.AsNoTracking().Where(r => r.DateUtc >= du && r.DateUtc < au).Select(r => new { r.DateUtc, r.Sens, r.Montant }).ToListAsync();
        DateTime Mois(DateTime utc) => new(Local(utc).Year, Local(utc).Month, 1);
        var mois = ventes.Select(l => Mois(l.DateUtc)).Concat(encaisse.Select(e => Mois(e.DateUtc))).Distinct().Order().ToList();
        var rangees = mois.Select(m =>
        {
            var v = ventes.Where(l => Mois(l.DateUtc) == m).ToList();
            var brut = v.Where(l => !l.Avoir).Sum(l => l.Ca);
            var avoirs = -v.Where(l => l.Avoir).Sum(l => l.Ca);
            var enc = encaisse.Where(e => Mois(e.DateUtc) == m).Sum(e => e.Sens * e.Montant);
            return (IReadOnlyList<object?>)[m.ToString("MM/yyyy"), v.Where(l => !l.Avoir).Select(l => l.DocumentId).Distinct().Count(), brut, avoirs, brut - avoirs, enc];
        }).ToList();
        return new TableauRapport(default, "", "",
            [new("Mois", FormatValeur.Texte, 14), new("Ventes", FormatValeur.Entier, 12), new("Ventes brutes", FormatValeur.Montant, 22),
             new("Avoirs", FormatValeur.Montant, 20), new("Chiffre d'affaires net", FormatValeur.Montant, 24), new("Encaissements nets", FormatValeur.Montant, 22)],
            rangees,
            ["TOTAL", rangees.Sum(r => (int)r[1]!), rangees.Sum(r => (decimal)r[2]!), rangees.Sum(r => (decimal)r[3]!), rangees.Sum(r => (decimal)r[4]!), rangees.Sum(r => (decimal)r[5]!)],
            "Magasin sans TVA : pas de TVA collectée ni déductible. Chiffres hors consignes.");
    }

    // ---------- Outils ----------

    private DateTime Maintenant => horloge.GetUtcNow().UtcDateTime;
    private DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), horloge.LocalTimeZone);
    private DateTime Utc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), horloge.LocalTimeZone);
    private string Date(DateTime utc) => Local(utc).ToString("dd/MM/yyyy");

    private string Periode(FiltreRapport f) =>
        (f.DuUtc, f.AuUtc) switch
        {
            (null, null) => "depuis le début",
            ({ } du, null) => $"du {Date(du)} à aujourd'hui",
            (null, { } au) => $"jusqu'au {Date(au.AddDays(-1))}",
            ({ } du, { } au) => $"du {Date(du)} au {Date(au.AddDays(-1))}",
        };

    private static decimal? Pct(decimal part, decimal total) => total == 0 ? null : Math.Round(part / total * 100, 1);

    private static string Texte(decimal montant) => $"{montant.ToString("#,0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} DA";
}
