using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class InventaireTests
{
    /// <summary>Allée B (B-01, B-02) : deux articles ; un troisième au comptoir.</summary>
    private static async Task<(int F1, int F2, int F3)> MagasinAsync(BaseDeTest t)
    {
        await t.ConnecterAdminAsync();
        Assert.True((await t.Emplacements.CreerSerieAsync(1, await ArticleTests.ZoneAsync(t, "RAY"), "B", new Plage(1, 2), null, null)).Ok);
        Assert.True((await t.Emplacements.CreerAsync(1, await ArticleTests.ZoneAsync(t, "CPT"), "CPT-01")).Ok);
        async Task<int> Article(string code, string empl, decimal stock, decimal pmp) => (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = code, Designation = "Pièce " + code, StockInitial = stock, PrixAchatDernier = pmp, PrixDetail = pmp * 2, EmplacementPrincipal = empl,
        })).Valeur;
        // Créés dans le désordre : la fiche suit l'ordre de passage des emplacements.
        var f2 = await Article("F2", "B-02", 5, 100);
        var f1 = await Article("F1", "B-01", 10, 600);
        var f3 = await Article("F3", "CPT-01", 3, 50);
        return (f1, f2, f3);
    }

    private static async Task<decimal> StockAsync(BaseDeTest t, int id) => (await t.Articles.LireAsync(id))!.StockQte;

    [Fact]
    public async Task Inventaire_d_une_allee_compte_et_ajuste_le_stock()
    {
        using var t = new BaseDeTest();
        var (f1, f2, f3) = await MagasinAsync(t);
        var r = await t.Inventaires.CreerAsync(null, PerimetreInventaire.Allee, "b");
        Assert.True(r.Ok, r.Erreur);
        var inv = (await t.Inventaires.LireAsync(r.Valeur))!;
        Assert.Equal("INV-2026-00001", inv.Resume.Numero);
        Assert.Equal("Allée B", inv.Resume.Libelle);
        Assert.Equal(["F1", "F2"], inv.Lignes.Select(l => l.Code).ToArray());

        Assert.True((await t.Inventaires.CompterAsync(r.Valeur, "f1", 8)).Ok);       // 2 de moins
        Assert.True((await t.Inventaires.CompterAsync(r.Valeur, "F2", 4)).Ok);
        Assert.True((await t.Inventaires.CompterAsync(r.Valeur, "F2", 2, ajouter: true)).Ok); // trouvé aussi ailleurs : 6 (1 de plus)
        var horsListe = await t.Inventaires.CompterAsync(r.Valeur, "F3", 3);         // trouvé dans l'allée, pas prévu
        Assert.True(horsListe.Ok);
        Assert.True(horsListe.Valeur!.Ajoutee);
        Assert.False((await t.Inventaires.CompterAsync(r.Valeur, "INCONNU", 1)).Ok);

        var avant = (await t.Inventaires.LireAsync(r.Valeur))!.Resume;
        Assert.Equal("3 / 3", avant.Avancement);
        Assert.Equal(2, avant.Ecarts);
        Assert.Equal(-2 * 600 + 1 * 100, avant.ValeurEcarts);

        Assert.True((await t.Inventaires.ValiderAsync(r.Valeur, nonComptesAZero: false)).Ok);
        Assert.Equal(8, await StockAsync(t, f1));
        Assert.Equal(6, await StockAsync(t, f2));
        Assert.Equal(3, await StockAsync(t, f3));
        await using var db = t.Db();
        var mouvements = await db.MouvementsStock.Where(m => m.Type == TypeMouvement.Inventaire).OrderBy(m => m.Id).ToListAsync();
        Assert.Equal([-2m, 1m], mouvements.Select(m => m.Quantite).ToArray());
        Assert.All(mouvements, m => Assert.Equal("INV-2026-00001", m.Document));
        Assert.Contains(db.JournalAudit, j => j.Action == AuditActions.InventaireValide);
        Assert.False((await t.Inventaires.CompterAsync(r.Valeur, "F1", 1)).Ok);
    }

    [Fact]
    public async Task Les_ventes_pendant_l_inventaire_ne_sont_pas_perdues()
    {
        using var t = new BaseDeTest();
        var (f1, _, _) = await MagasinAsync(t);
        var inv = (await t.Inventaires.CreerAsync(null, PerimetreInventaire.Allee, "B")).Valeur;
        // Le magasin reste ouvert : 3 filtres F1 vendus après la création, avant le comptage.
        Assert.True((await t.Caisse.OuvrirAsync(0)).Ok);
        var comptoir = (await t.Clients.RechercherAsync(new Services.Tiers.FiltreClients("comptoir"))).Single().Id;
        Assert.True((await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Ticket, ClientId = comptoir, Lignes = [new LigneSaisie(f1, 3)] },
            [new PaiementSaisie(ModePaiement.Especes, 3_600)])).Ok);
        Assert.True((await t.Inventaires.CompterAsync(inv, "F1", 7)).Ok); // il en reste bien 7 en rayon
        // Puis encore une vente après le comptage, avant la validation.
        Assert.True((await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Ticket, ClientId = comptoir, Lignes = [new LigneSaisie(f1, 1)] },
            [new PaiementSaisie(ModePaiement.Especes, 1_200)])).Ok);

        Assert.True((await t.Inventaires.ValiderAsync(inv, nonComptesAZero: false)).Ok);
        Assert.Equal(6, await StockAsync(t, f1)); // aucun écart : 10 − 3 = 7 comptés, puis − 1
        await using var db = t.Db();
        Assert.False(await db.MouvementsStock.AnyAsync(m => m.Type == TypeMouvement.Inventaire));
    }

    [Fact]
    public async Task Inventaire_complet_met_a_zero_ce_qui_n_est_pas_trouve()
    {
        using var t = new BaseDeTest();
        var (f1, f2, f3) = await MagasinAsync(t);
        var inv = (await t.Inventaires.CreerAsync(null, PerimetreInventaire.Tout, null)).Valeur;
        Assert.Equal(3, (await t.Inventaires.LireAsync(inv))!.Lignes.Count);
        Assert.False((await t.Inventaires.CreerAsync(null, PerimetreInventaire.Tout, null)).Ok); // déjà un en cours
        Assert.True((await t.Inventaires.CompterAsync(inv, "F1", 10)).Ok);

        Assert.True((await t.Inventaires.ValiderAsync(inv, nonComptesAZero: true)).Ok);
        Assert.Equal(10, await StockAsync(t, f1));
        Assert.Equal(0, await StockAsync(t, f2));
        Assert.Equal(0, await StockAsync(t, f3));
    }

    [Fact]
    public async Task Fiche_de_comptage_dans_l_ordre_de_passage_et_allees_a_compter()
    {
        using var t = new BaseDeTest();
        await MagasinAsync(t);
        var inv = (await t.Inventaires.CreerAsync("Comptage de printemps", PerimetreInventaire.Tout, null)).Valeur;

        var aveugle = (await t.Inventaires.FicheAsync(inv, avecTheorique: false))!;
        Assert.Equal("Fiche d'inventaire INV-2026-00001", aveugle.Titre);
        Assert.DoesNotContain(aveugle.Colonnes, c => c.Titre == "Stock appli.");
        Assert.Equal(["B-01", "B-02", "CPT-01"], aveugle.Lignes.Select(l => (string)l[0]!).ToArray());
        Assert.Contains((await t.Inventaires.FicheAsync(inv, avecTheorique: true))!.Colonnes, c => c.Titre == "Stock appli.");

        var allees = await t.Inventaires.AlleesAsync();
        Assert.Equal("B", Assert.Single(allees).Allee);
        Assert.Null(allees[0].DernierInventaireUtc);

        Assert.True((await t.Inventaires.AnnulerAsync(inv)).Ok);
        var allee = (await t.Inventaires.CreerAsync(null, PerimetreInventaire.Allee, "B")).Valeur;
        Assert.True((await t.Inventaires.CompterAsync(allee, "F1", 10)).Ok);
        Assert.True((await t.Inventaires.ValiderAsync(allee, false)).Ok);
        Assert.NotNull((await t.Inventaires.AlleesAsync()).Single().DernierInventaireUtc);
    }

    [Fact]
    public async Task Sans_le_droit_pas_d_inventaire()
    {
        using var t = new BaseDeTest();
        await MagasinAsync(t);
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.Inventaires.CreerAsync(null, PerimetreInventaire.Tout, null)).Ok);
        t.RouvrirSession("admin");
        await t.ConnecterAvecRoleAsync(RoleCodes.Magasinier);
        Assert.True((await t.Inventaires.CreerAsync(null, PerimetreInventaire.Tout, null)).Ok);
    }
}
