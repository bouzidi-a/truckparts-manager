using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Impression;
using TruckParts.Services.Stock;

namespace TruckParts.Tests;

public class TransfertTests
{
    [Fact]
    public async Task Nouveau_depot_avec_sa_reception_et_codes_uniques()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var ray1 = await ArticleTests.ZoneAsync(t, "RAY");
        var dep2 = await t.Emplacements.CreerDepotAsync("dep2", "Dépôt d'El Eulma", "Zone d'activité");
        Assert.True(dep2.Ok, dep2.Erreur);
        Assert.False((await t.Emplacements.CreerDepotAsync("DEP2", "Encore", null)).Ok);
        Assert.Equal(["MAG", "DEP2"], (await t.Emplacements.ListerDepotsAsync()).Select(d => d.Code));
        var rec = Assert.Single(await t.Emplacements.ListerAsync(dep2.Valeur));
        Assert.Equal("DEP2-REC", rec.Code);

        // Un code d'emplacement ne peut pas exister dans deux dépôts : la recherche par code doit rester sans ambiguïté.
        var ray2 = (await t.Emplacements.ListerZonesAsync(dep2.Valeur)).Single(z => z.Code == "RAY").Id;
        Assert.True((await t.Emplacements.CreerAsync(dep2.Valeur, ray2, "R-01")).Ok);
        Assert.False((await t.Emplacements.CreerAsync(1, ray1, "R-01")).Ok);
        Assert.Equal(0, (await t.Emplacements.CreerSerieAsync(1, ray1, "R", new Plage(1, 1), null, null)).Valeur!.Crees);
    }

    [Fact]
    public async Task Transfert_entre_depots_garde_le_stock_total()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.True((await t.Emplacements.CreerSerieAsync(1, await ArticleTests.ZoneAsync(t, "RAY"), "B", new Plage(1, 3), null, null)).Ok);
        var f1 = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "F1", Designation = "Filtre à huile", StockInitial = 10, PrixAchatDernier = 600, PrixDetail = 1_000, EmplacementPrincipal = "B-01",
        })).Valeur;
        var dep2 = (await t.Emplacements.CreerDepotAsync("DEP2", "Dépôt d'El Eulma", null)).Valeur;
        var saisie = new TransfertSaisie { DepotSourceId = 1, DepotDestinationId = dep2, Transporteur = "Mourad", Lignes = [new LigneTransfertSaisie(f1, 4)] };

        Assert.False((await t.Transferts.ValiderAsync(saisie)).Ok); // mode simple : stock par dépôt inconnu
        Assert.True((await t.Rangement.DefinirReglagesAsync(new ReglagesStock { ModeDetaille = true })).Ok);
        Assert.False((await t.Transferts.ValiderAsync(new TransfertSaisie { DepotSourceId = 1, DepotDestinationId = 1, Lignes = saisie.Lignes })).Ok);
        Assert.False((await t.Transferts.ValiderAsync(new TransfertSaisie { DepotSourceId = 1, DepotDestinationId = dep2, Lignes = [new LigneTransfertSaisie(f1, 11)] })).Ok);

        var bt = await t.Transferts.ValiderAsync(saisie);
        Assert.True(bt.Ok, bt.Erreur);
        var detail = (await t.Transferts.LireAsync(bt.Valeur))!;
        Assert.Equal("BT-2026-00001", detail.Numero);
        var ligne = Assert.Single(detail.Lignes);
        Assert.Equal(("B-01", "DEP2-REC", 4m), (ligne.EmplacementSource, ligne.EmplacementDestination, ligne.Quantite));
        Assert.Equal(2_400, detail.Valeur);

        var quantites = (await t.Rangement.QuantitesAsync(f1)).ToDictionary(q => q.Code, q => q.Quantite);
        Assert.Equal(6, quantites["B-01"]);
        Assert.Equal(4, quantites["DEP2-REC"]);
        Assert.Equal(10, (await t.Articles.LireAsync(f1))!.StockQte);
        Assert.Equal(4, Assert.Single(await t.Transferts.ArticlesDuDepotAsync(dep2, "F1")).Quantite);
        Assert.Equal(6, Assert.Single(await t.Transferts.ArticlesDuDepotAsync(1, null)).Quantite);

        // Retour vers un emplacement choisi du magasin.
        Assert.False((await t.Transferts.ValiderAsync(new TransfertSaisie { DepotSourceId = dep2, DepotDestinationId = 1, Lignes = [new LigneTransfertSaisie(f1, 1, Destination: "DEP2-REC")] })).Ok);
        Assert.True((await t.Transferts.ValiderAsync(new TransfertSaisie { DepotSourceId = dep2, DepotDestinationId = 1, Lignes = [new LigneTransfertSaisie(f1, 1, Destination: "B-03")] })).Ok);
        Assert.Equal(1, (await t.Rangement.QuantitesAsync(f1)).Single(q => q.Code == "B-03").Quantite);
        Assert.Equal(2, (await t.Transferts.ListerAsync()).Count);

        await using (var db = t.Db())
        {
            var mouvements = await db.MouvementsStock.Where(m => m.Type == TypeMouvement.Transfert).OrderBy(m => m.Id).ToListAsync();
            Assert.Equal(["BT-2026-00001", "BT-2026-00002"], mouvements.Select(m => m.Document));
            Assert.All(mouvements, m => Assert.Equal(10, m.StockApres));
            Assert.Contains(await db.JournalAudit.Select(j => j.Action).ToListAsync(), a => a == AuditActions.TransfertDepot);
        }

        var page = MiseEnPage.Composer(ModelesDepart.Creer(TypeModele.BonTransfert, ModelesDepart.Classique),
            DonneesImpression.Depuis(detail, MiseEnPageTests.Societe())).Single();
        var textes = page.Formes.OfType<FormeTexte>().Select(f => f.Texte).ToList();
        Assert.Contains("BON DE TRANSFERT", textes);
        Assert.Contains("Magasin principal → Dépôt d'El Eulma", textes);
        Assert.Contains("DEP2-REC", textes);
        Assert.Contains("Reçu par (nom, date, signature)", textes);
        Assert.DoesNotContain("Valeur", textes); // pas de montant sur un bon de transfert, sauf si le modèle le demande
    }
}
