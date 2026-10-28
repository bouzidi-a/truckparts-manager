using Microsoft.EntityFrameworkCore;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Achats;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Stock;
using TruckParts.Domain;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class RangementTests
{
    /// <summary>Allée B (B-01, B-02, B-03), un article F1 rangé en B-01 (10 en stock), un article sans emplacement (4 en stock).</summary>
    private static async Task<(int F1, int Libre)> MagasinAsync(BaseDeTest t)
    {
        await t.ConnecterAdminAsync();
        Assert.True((await t.Emplacements.CreerSerieAsync(1, await ArticleTests.ZoneAsync(t, "RAY"), "B", new Plage(1, 3), null, null)).Ok);
        var f1 = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "F1", Designation = "Filtre à huile", StockInitial = 10, PrixAchatDernier = 600, PrixDetail = 1_000, EmplacementPrincipal = "B001",
            EmplacementsSecondaires = ["B003"],
        })).Valeur;
        var libre = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "L1", Designation = "Pièce sans place", StockInitial = 4, PrixAchatDernier = 10 })).Valeur;
        return (f1, libre);
    }

    private static async Task DetailleAsync(BaseDeTest t) =>
        Assert.True((await t.Rangement.DefinirReglagesAsync(new ReglagesStock { ModeDetaille = true })).Ok);

    private static async Task<Dictionary<string, decimal>> QuantitesAsync(BaseDeTest t, int article) =>
        (await t.Rangement.QuantitesAsync(article)).ToDictionary(q => q.Code, q => q.Quantite);

    [Fact]
    public async Task Passage_au_mode_detaille_pose_le_stock_au_principal_ou_en_reception()
    {
        using var t = new BaseDeTest();
        var (f1, libre) = await MagasinAsync(t);
        Assert.Equal(new Dictionary<string, decimal> { ["B001"] = 10, ["B003"] = 0 }, await QuantitesAsync(t, f1)); // mode simple : tout au principal

        await DetailleAsync(t);
        Assert.Equal(new Dictionary<string, decimal> { ["B001"] = 10, ["B003"] = 0 }, await QuantitesAsync(t, f1));
        Assert.Equal(new Dictionary<string, decimal> { ["REC"] = 4 }, await QuantitesAsync(t, libre));
        Assert.True((await t.Rangement.ReglagesAsync()).ModeDetaille);
    }

    [Fact]
    public async Task Transferts_puis_vente_prise_au_principal_puis_ailleurs()
    {
        using var t = new BaseDeTest();
        var (f1, _) = await MagasinAsync(t);
        Assert.False((await t.Stock.TransfererAsync(f1, "B001", "B003", 2)).Ok); // mode simple
        await DetailleAsync(t);

        Assert.True((await t.Stock.TransfererAsync(f1, "B001", "B003", 7, "Réserve")).Ok);
        Assert.False((await t.Stock.TransfererAsync(f1, "B001", "B003", 5)).Ok); // il n'en reste que 3
        Assert.True((await t.Stock.TransfererAsync(f1, "B003", "B002", 1)).Ok);   // nouvel emplacement pour l'article
        Assert.Equal(new Dictionary<string, decimal> { ["B001"] = 3, ["B002"] = 1, ["B003"] = 6 }, await QuantitesAsync(t, f1));
        Assert.Equal(10, (await t.Articles.LireAsync(f1))!.StockQte);

        Assert.True((await t.Caisse.OuvrirAsync(0)).Ok);
        var comptoir = (await t.Clients.RechercherAsync(new FiltreClients("comptoir"))).Single().Id;
        Assert.True((await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Ticket, ClientId = comptoir, Lignes = [new LigneSaisie(f1, 5)] },
            [new PaiementSaisie(ModePaiement.Especes, 5_000)])).Ok);
        // 3 au principal, puis les 2 autres dans l'ordre de passage (B-02 avant B-03).
        Assert.Equal(new Dictionary<string, decimal> { ["B001"] = 0, ["B002"] = 0, ["B003"] = 5 }, await QuantitesAsync(t, f1));

        await using var db = t.Db();
        var transferts = await db.MouvementsStock.Where(m => m.Type == TypeMouvement.Transfert).ToListAsync();
        Assert.Equal(2, transferts.Count);
        Assert.All(transferts, m => Assert.Equal(10, m.StockApres));
    }

    [Fact]
    public async Task Reception_rangee_a_l_emplacement_de_la_ligne()
    {
        using var t = new BaseDeTest();
        var (f1, _) = await MagasinAsync(t);
        await DetailleAsync(t);
        var fournisseur = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "Sétif Pièces" })).Valeur;
        Assert.True((await t.Achats.ValiderAsync(new AchatSaisie
        {
            Type = TypeAchat.Reception, FournisseurId = fournisseur, Lignes = [new LigneAchatSaisie(f1, 6, 600, Emplacement: "B003")],
        })).Ok);
        Assert.Equal(new Dictionary<string, decimal> { ["B001"] = 10, ["B003"] = 6 }, await QuantitesAsync(t, f1));
        Assert.False((await t.Achats.ValiderAsync(new AchatSaisie
        {
            Type = TypeAchat.Reception, FournisseurId = fournisseur, Lignes = [new LigneAchatSaisie(f1, 1, 600, Emplacement: "Z-99")],
        })).Ok);
    }

    [Fact]
    public async Task Retirer_un_emplacement_de_la_fiche_garde_sa_quantite()
    {
        using var t = new BaseDeTest();
        var (f1, _) = await MagasinAsync(t);
        await DetailleAsync(t);
        Assert.True((await t.Stock.TransfererAsync(f1, "B001", "B003", 4)).Ok);
        var fiche = (await t.Articles.LireAsync(f1))!;
        fiche.EmplacementsSecondaires = [];
        fiche.EmplacementPrincipal = "B002";
        Assert.True((await t.Articles.EnregistrerAsync(fiche)).Ok);
        Assert.Equal(new Dictionary<string, decimal> { ["B002"] = 10 }, await QuantitesAsync(t, f1));
    }

    [Fact]
    public async Task Plan_du_magasin_et_recherche()
    {
        using var t = new BaseDeTest();
        await MagasinAsync(t);
        var (plan, trouves) = await t.Rangement.PlanAsync("f1");
        var b = Assert.Single(plan);
        Assert.Equal("B", b.Allee);
        Assert.Equal(["001", "002", "003"], b.Travees.Select(c => c.Travee).ToArray());
        Assert.Equal(1, b.Travees[0].Articles);
        Assert.Equal(10, b.Travees[0].Quantite);
        Assert.True(b.Travees[1].Vide);
        Assert.Equal(["B001", "B003"], trouves.Order().ToArray());
    }

    [Fact]
    public async Task Controles_sans_emplacement_vide_et_reception_pas_rangee()
    {
        using var t = new BaseDeTest();
        var (_, libre) = await MagasinAsync(t);
        var controles = await t.Rangement.ControlesAsync();
        Assert.Contains(controles, c => c.Type == TypeControle.SansEmplacement && c.Code == "L1");
        Assert.Contains(controles, c => c.Type == TypeControle.EmplacementVide && c.Emplacement == "B002");

        await DetailleAsync(t); // L1 part en réception (REC)
        Assert.DoesNotContain(await t.Rangement.ControlesAsync(), c => c.Type == TypeControle.EnReceptionTropLongtemps);
        await using (var db = t.Db())
        {
            // Une entrée en REC il y a 3 jours.
            var rec = await db.Emplacements.SingleAsync(e => e.Code == "REC");
            db.MouvementsStock.Add(new MouvementStock { ArticleId = libre, DateUtc = t.Horloge.GetUtcNow().UtcDateTime, Type = TypeMouvement.Achat, Quantite = 0, EmplacementDestinationId = rec.Id });
            await db.SaveChangesAsync();
        }
        t.Horloge.Avancer(TimeSpan.FromDays(3));
        var apres = await t.Rangement.ControlesAsync();
        var aRanger = Assert.Single(apres, c => c.Type == TypeControle.EnReceptionTropLongtemps);
        Assert.Equal("L1", aRanger.Code);
        Assert.Equal(4, aRanger.Quantite);
    }

    [Fact]
    public async Task Suggestions_ABC_et_bon_de_preparation_dans_l_ordre_de_passage()
    {
        using var t = new BaseDeTest();
        var (f1, _) = await MagasinAsync(t);
        var f2 = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "F2", Designation = "Courroie", StockInitial = 5, PrixDetail = 500, EmplacementPrincipal = "B002" })).Valeur;
        Assert.True((await t.Caisse.OuvrirAsync(0)).Ok);
        var comptoir = (await t.Clients.RechercherAsync(new FiltreClients("comptoir"))).Single().Id;
        for (var i = 0; i < 5; i++)
            Assert.True((await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Ticket, ClientId = comptoir, Lignes = [new LigneSaisie(f1, 1)] },
                [new PaiementSaisie(ModePaiement.Especes, 1_000)])).Ok);

        var suggestions = await t.Rangement.SuggestionsAsync();
        var f1Suggestion = Assert.Single(suggestions, s => s.Code == "F1");
        Assert.Equal("A", f1Suggestion.Classe);
        Assert.Contains("comptoir", f1Suggestion.Conseil);

        // Lignes saisies dans le désordre : le bon suit l'allée (B-01 puis B-02).
        var bl = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.BonLivraison, ClientId = comptoir,
            Lignes = [new LigneSaisie(f2, 1), new LigneSaisie(f1, 2)] }, [new PaiementSaisie(ModePaiement.Especes, 2_500)]);
        Assert.True(bl.Ok, bl.Erreur);
        var bon = (await t.Rangement.BonPreparationAsync(bl.Valeur))!;
        Assert.Equal(["F1", "F2"], bon.Lignes.Select(l => (string)l[1]!).ToArray());
        Assert.Equal("B001", bon.Lignes[0][0]);
    }
}
