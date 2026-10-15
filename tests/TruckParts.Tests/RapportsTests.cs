using ClosedXML.Excel;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Achats;
using TruckParts.Services.Impression;
using TruckParts.Services.Rapports;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class RapportsTests
{
    private static async Task<TableauRapport> RapportAsync(BaseDeTest t, TypeRapport type, FiltreRapport? filtre = null)
    {
        var r = await t.Rapports.CalculerAsync(type, filtre ?? new FiltreRapport());
        Assert.True(r.Ok, r.Erreur);
        return r.Valeur!;
    }

    private static decimal Valeur(TableauRapport t, string libelle, int colonne)
    {
        var ligne = t.Lignes.Single(l => (l[1] as string) == libelle || (l[0] as string) == libelle);
        return ligne[colonne] is decimal d ? d : Convert.ToDecimal(ligne[colonne]);
    }

    /// <summary>
    /// Une journée : ticket de 2 filtres au comptoir (2 000 DA), puis facture sur ce ticket (ne compte pas deux fois),
    /// BL de 3 filtres au garage (2 700 DA) facturé ensuite, avoir d'un filtre du BL (900 DA). Coût d'un filtre : 600 DA.
    /// </summary>
    private static async Task<VenteTests.Magasin> JourneeAsync(BaseDeTest t)
    {
        var m = await VenteTests.MagasinAsync(t);
        var ticket = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Ticket, ClientId = m.Comptoir, Lignes = [new LigneSaisie(m.Filtre, 2)] },
            [new PaiementSaisie(ModePaiement.Especes, 2_000)]);
        Assert.True(ticket.Ok, ticket.Erreur);
        Assert.True((await t.Ventes.FacturerAsync([ticket.Valeur])).Ok);
        var bl = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.BonLivraison, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 3)] });
        Assert.True(bl.Ok, bl.Erreur);
        Assert.True((await t.Ventes.FacturerAsync([bl.Valeur])).Ok);
        var ligneBl = (await t.Ventes.LireAsync(bl.Valeur))!.Lignes.Single();
        Assert.True((await t.Ventes.CreerAvoirAsync(bl.Valeur, [new LigneSaisie(null, 1, LigneOrigineId: ligneBl.Id)], false, "erreur de référence")).Ok);
        return m;
    }

    [Fact]
    public async Task Ventes_sans_double_compte_des_factures_et_avoirs_deduits()
    {
        using var t = new BaseDeTest();
        await JourneeAsync(t);

        var parJour = await RapportAsync(t, TypeRapport.VentesParJour);
        var jour = Assert.Single(parJour.Lignes);
        Assert.Equal(2, jour[1]);                     // ticket + BL (les factures de reprise ne sont pas des ventes de plus)
        Assert.Equal(2_000m + 2_700 - 900, jour[2]);  // CA
        Assert.Equal(4 * 600m, jour[3]);              // coût : 2 + 3 − 1 filtres
        Assert.Equal(3_800m - 2_400, jour[4]);        // marge
        Assert.Equal(36.8m, jour[5]);

        var parVendeur = await RapportAsync(t, TypeRapport.VentesParVendeur);
        Assert.Equal(3_800m, parVendeur.Lignes.Single()[2]);
        var parClient = await RapportAsync(t, TypeRapport.VentesParClient);
        Assert.Equal(1_800m, parClient.Lignes.Single(l => (string)l[0]! == "Garage Nour")[2]);

        var top = await RapportAsync(t, TypeRapport.TopArticles);
        Assert.Equal(4m, top.Lignes.Single()[4]);
        Assert.Equal(3_800m, top.Lignes.Single()[5]);

        var comptable = await RapportAsync(t, TypeRapport.ChiffreAffairesComptable);
        Assert.Equal([4_700m, 900m, 3_800m], comptable.Lignes.Single().Skip(2).Take(3).Cast<decimal>().ToArray());

        var bilan = await RapportAsync(t, TypeRapport.BilanMois);
        Assert.Equal(3_800, Valeur(bilan, "Chiffre d'affaires (hors consignes)", 2));
        Assert.Equal(1_400, Valeur(bilan, "Marge brute", 2));
        Assert.Equal(2_000, Valeur(bilan, "Encaissé des clients", 2));
        Assert.Equal(1_800, Valeur(bilan, "Créances clients (ce qu'on nous doit)", 2)); // BL 2 700 − avoir 900
        Assert.Equal(6 * 600, Valeur(bilan, "Valeur du stock au PMP", 2));             // 10 − 2 − 3 + 1
    }

    [Fact]
    public async Task Periode_filtre_les_ventes()
    {
        using var t = new BaseDeTest();
        await JourneeAsync(t);
        var demain = t.Horloge.GetUtcNow().UtcDateTime.Date.AddDays(1);
        var vide = await RapportAsync(t, TypeRapport.VentesParJour, new FiltreRapport(demain, demain.AddDays(1)));
        Assert.Empty(vide.Lignes);
        Assert.Equal("du 15/10/2026 au 15/10/2026", vide.Periode);
    }

    [Fact]
    public async Task Tableau_de_bord_du_jour()
    {
        using var t = new BaseDeTest();
        var m = await JourneeAsync(t);
        await t.Articles.EnregistrerAsync(new Services.Catalogue.ArticleFiche { Code = "VIDE", Designation = "Pièce épuisée" });
        Assert.True((await t.Reglements.EncaisserAsync(m.Garage,
            new PaiementSaisie(ModePaiement.Cheque, 500, "0099", "CPA", t.Horloge.GetUtcNow().UtcDateTime.AddDays(3)))).Ok);

        var tb = await t.Rapports.TableauDeBordAsync();
        Assert.Equal(3_800, tb.CaJour);
        Assert.Equal(2, tb.VentesJour);
        Assert.Equal(1_400, tb.MargeMois);
        Assert.Equal(2_500, tb.EncaissementsJour);
        Assert.Equal(1, tb.Ruptures);
        Assert.Equal(500, tb.ChequesClientsSemaine);
        Assert.Equal(1_300, tb.Creances);
        Assert.Equal(14, tb.DerniersJours.Count);
        Assert.Equal(3_800, tb.DerniersJours[^1].Ca);
    }

    [Fact]
    public async Task Stock_dormant_creances_par_anciennete_et_dettes()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t);
        var bl = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.BonLivraison, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 2)] });
        Assert.True(bl.Ok, bl.Erreur);
        var fournisseur = (await t.Fournisseurs.EnregistrerAsync(new Services.Tiers.FournisseurFiche { Nom = "Sétif Pièces" })).Valeur;
        Assert.True((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Reception, FournisseurId = fournisseur, Lignes = [new LigneAchatSaisie(m.Filtre, 5, 600)] })).Ok);

        t.Horloge.Avancer(TimeSpan.FromDays(45));
        var creances = await RapportAsync(t, TypeRapport.CreancesClients);
        var garage = creances.Lignes.Single();
        Assert.Equal(1_800m, garage[3]);
        Assert.Equal(0m, garage[4]);
        Assert.Equal(1_800m, garage[5]); // 31 à 60 jours

        var dettes = await RapportAsync(t, TypeRapport.DettesFournisseurs);
        Assert.Equal(3_000m, dettes.Lignes.Single()[4]);

        Assert.Empty((await RapportAsync(t, TypeRapport.StockDormant, new FiltreRapport(Mois: 6))).Lignes);
        t.Horloge.Avancer(TimeSpan.FromDays(200));
        var dormant = await RapportAsync(t, TypeRapport.StockDormant, new FiltreRapport(Mois: 6));
        Assert.Equal("F1", dormant.Lignes.Single()[0]);
        Assert.Equal(13m * 600, dormant.Lignes.Single()[5]);
    }

    [Fact]
    public async Task Journal_de_caisse_et_depenses()
    {
        using var t = new BaseDeTest();
        await JourneeAsync(t);
        Assert.True((await t.Caisse.SaisirDepenseAsync("Transport", 300, ModePaiement.Especes, "taxi")).Ok);
        Assert.True((await t.Caisse.SaisirDepenseAsync("Loyer", 20_000, ModePaiement.Virement, null)).Ok);

        var journal = await RapportAsync(t, TypeRapport.JournalCaisse);
        Assert.Equal(2_000m, journal.Total![3]);
        Assert.Equal(300m, journal.Total[4]);
        Assert.Contains(journal.Lignes, l => ((string)l[2]!).StartsWith("Ouverture de caisse"));

        var depenses = await RapportAsync(t, TypeRapport.DepensesParCategorie);
        Assert.Equal("Loyer", depenses.Lignes[0][0]);
        Assert.Equal(20_300m, depenses.Total![2]);
    }

    [Fact]
    public async Task Droits_rapports_et_prix_d_achat()
    {
        using var t = new BaseDeTest();
        await JourneeAsync(t);
        t.RouvrirSession("admin");
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.Rapports.CalculerAsync(TypeRapport.VentesParJour, new FiltreRapport())).Ok);
        // Le vendeur voit l'accueil, mais pas la marge ni la valeur du stock.
        var tb = await t.Rapports.TableauDeBordAsync();
        Assert.Null(tb.MargeMois);
        Assert.Null(tb.ValeurStock);
    }

    [Fact]
    public async Task Export_Excel_et_impression_A4()
    {
        using var t = new BaseDeTest();
        await JourneeAsync(t);
        var rapport = await RapportAsync(t, TypeRapport.VentesParJour);

        var chemin = Path.Combine(t.Dossier, "ventes.xlsx");
        ExportRapport.VersExcel(rapport, chemin, "Magasin test");
        using (var classeur = new XLWorkbook(chemin))
        {
            var f = classeur.Worksheet(1);
            Assert.Equal("Ventes par jour", f.Cell(1, 1).GetString());
            var entete = f.RowsUsed().First(r => r.Cell(1).GetString() == "Jour").RowNumber();
            Assert.Equal(3_800, f.Cell(entete + 1, 3).GetDouble());
            Assert.Equal("TOTAL", f.Cell(entete + 2, 1).GetString());
        }

        var (modele, donnees) = ExportRapport.PourImpression(rapport, new SocieteInfo { RaisonSociale = "Magasin test" });
        var page = MiseEnPage.Composer(modele, donnees).Single();
        var textes = page.Formes.OfType<FormeTexte>().Select(f => f.Texte).ToList();
        Assert.Contains("VENTES PAR JOUR", textes);
        Assert.Contains("Magasin test", textes);
        Assert.Contains("3 800,00", textes);
        Assert.Contains("TOTAL", textes);
    }
}
