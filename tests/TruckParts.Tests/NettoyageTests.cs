using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class NettoyageTests
{
    [Fact]
    public async Task Les_donnees_reprises_sont_controlees()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "FH-001", Designation = "Filtre à huile DXi11", PrixDetail = 1_000, PrixAchatDernier = 600, StockInitial = 5 })).Ok);
        var doublon = await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "FH 001", Designation = "Filtre huile", PrixDetail = 1_100, PrixAchatDernier = 650, StockInitial = 2 });
        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "SANS-PRIX", Designation = "Joint", StockInitial = 3 })).Ok);
        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "PERTE", Designation = "Courroie", PrixDetail = 500, PrixAchatDernier = 800 })).Ok);
        Assert.True((await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Garage Nour", Telephone = "0550 12 34 56", Type = TypeClient.Garage })).Ok);
        Assert.True((await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Garage  NOUR", Telephone = "0661 00 00 00", Type = TypeClient.Particulier })).Ok);
        Assert.True((await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Transports Hamdi", Telephone = "0550123456", Type = TypeClient.Transporteur, Nif = "001919012345678" })).Ok);

        var points = await t.Nettoyage.ControlerAsync();
        string[] Controles(string code) => points.Where(p => p.Code == code).Select(p => p.Controle).ToArray();

        Assert.True(doublon.Ok, doublon.Erreur);
        Assert.Contains("Code en double", Controles("FH-001"));
        Assert.Contains("Sans prix de vente", Controles("SANS-PRIX"));
        Assert.Contains("Sans coût d'achat", Controles("SANS-PRIX"));
        Assert.Contains("Prix sous le coût", Controles("PERTE"));
        Assert.Contains("Sans famille", Controles("PERTE"));
        Assert.Equal(GraviteNettoyage.Bloquant, points.First().Gravite); // le plus urgent en premier
        // Même nom (sans tenir compte des espaces et majuscules) et même téléphone.
        var doublonsClients = points.Where(p => p.Fiche == FicheNettoyage.Client && p.Controle == "Doublon probable").ToList();
        Assert.Equal(4, doublonsClients.Count);
        Assert.Contains(doublonsClients, p => p.Detail.StartsWith("Même téléphone 0550123456"));
        Assert.Contains(points, p => p.Controle == "Sans NIF" && p.Libelle == "Garage Nour");
        Assert.DoesNotContain(points, p => p.Libelle == "Client comptoir");

        var bilan = await t.Nettoyage.BilanAsync();
        Assert.Equal(4, bilan.Articles);
        Assert.Equal(10, bilan.QuantiteEnStock);
        Assert.Equal(5 * 600m + 2 * 650m, bilan.ValeurStock);
    }

    [Fact]
    public async Task Fusion_d_un_article_en_double_sans_histoire()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t);
        var garde = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "FH-001", Designation = "Filtre à huile", PrixDetail = 1_000, PrixAchatDernier = 600, StockInitial = 4 })).Valeur;
        var doublon = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "FH-OLD", Designation = "Filtre à huile", PrixDetail = 1_100, PrixAchatDernier = 900, StockInitial = 2,
            References = [new ReferenceSaisie(TypeReference.OE, "Renault Trucks", "7420541379")],
        })).Valeur;
        var vendu = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "VENDU", Designation = "Filtre", PrixDetail = 1_000, StockInitial = 5 })).Valeur;

        Assert.True((await t.Nettoyage.FusionnerArticlesAsync(garde, doublon)).Ok);
        var fiche = (await t.Articles.LireAsync(garde))!;
        Assert.Equal(6, fiche.StockQte);
        Assert.Contains(fiche.References, r => r.Numero == "7420541379");
        Assert.Contains(fiche.References, r => r.Numero == "FH-OLD" && r.Type == TypeReference.Ancienne);
        await using (var db = t.Db())
        {
            var a = await db.Articles.SingleAsync(x => x.Id == garde);
            Assert.Equal(700, a.Pmp); // (4 × 600 + 2 × 900) / 6
            Assert.False((await db.Articles.SingleAsync(x => x.Id == doublon)).Actif);
            Assert.Equal(2, await db.MouvementsStock.CountAsync(m => m.ArticleId == garde));
        }
        Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("FH-OLD"))); // l'ancien code retrouve l'article gardé

        // Un article qui a déjà été vendu ne se fusionne pas.
        Assert.True((await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Ticket, ClientId = m.Comptoir, Lignes = [new LigneSaisie(vendu, 1)] },
            [new PaiementSaisie(ModePaiement.Especes, 1_000)])).Ok);
        var refus = await t.Nettoyage.FusionnerArticlesAsync(garde, vendu);
        Assert.False(refus.Ok);
        Assert.Contains("ventes", refus.Erreur);
    }

    [Fact]
    public async Task Liste_de_mise_en_service_cochee_par_le_gerant()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.Equal(MiseEnService.Etapes.Count, MiseEnService.Etapes.Select(e => e.Code).Distinct().Count());
        Assert.All(await t.MiseEnService.LireAsync(), e => Assert.False(e.Etat.Fait));

        Assert.True((await t.MiseEnService.CocherAsync("societe", true, "NIF à vérifier avec le comptable")).Ok);
        var societe = (await t.MiseEnService.LireAsync()).Single(e => e.Etape.Code == "societe");
        Assert.True(societe.Etat.Fait);
        Assert.Equal("admin", societe.Etat.Par);
        Assert.Equal(t.Horloge.GetUtcNow().UtcDateTime, societe.Etat.LeUtc);
        Assert.Equal("NIF à vérifier avec le comptable", societe.Etat.Note);
        Assert.False((await t.MiseEnService.CocherAsync("inconnue", true, null)).Ok);

        var tableau = await t.MiseEnService.TableauAsync();
        Assert.Equal(MiseEnService.Etapes.Count, tableau.Lignes.Count);
        Assert.Equal("☑", tableau.Lignes[0][1]);
        Assert.StartsWith("1 étape(s) faite(s)", tableau.Periode);

        Assert.True((await t.MiseEnService.CocherAsync("societe", false, null)).Ok);
        Assert.Null((await t.MiseEnService.LireAsync()).Single(e => e.Etape.Code == "societe").Etat.Par);

        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.MiseEnService.CocherAsync("societe", true, null)).Ok);
    }

    [Fact]
    public async Task Fusion_d_un_client_en_double_reprend_son_solde_d_ouverture()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var garde = (await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Garage Nour", Telephone = "0550 12 34 56", SoldeInitial = 10_000 })).Valeur;
        var doublon = (await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Garage Nour", Telephone = "0661 00 00 00", Nif = "001919012345678", SoldeInitial = 2_500 })).Valeur;
        Assert.True((await t.Nettoyage.FusionnerClientsAsync(garde, doublon)).Ok);
        var fiche = (await t.Clients.LireAsync(garde))!;
        Assert.Equal(12_500, fiche.SoldeInitial);
        Assert.Equal("0661 00 00 00", fiche.Telephone2);
        Assert.Equal("001919012345678", fiche.Nif);
        Assert.False((await t.Clients.LireAsync(doublon))!.Actif);
        Assert.Equal(12_500, (await t.Nettoyage.BilanAsync()).SoldesClients);
    }
}
