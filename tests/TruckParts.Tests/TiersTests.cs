using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Tiers;

namespace TruckParts.Tests;

public class ClientTests
{
    [Fact]
    public async Task Le_client_comptoir_existe_et_ne_peut_pas_etre_desactive()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var comptoir = Assert.Single(await t.Clients.RechercherAsync(new FiltreClients()));
        Assert.True(comptoir.EstComptoir);
        Assert.Equal(DatabaseInitializer.CodeClientComptoir, comptoir.Code);

        var fiche = (await t.Clients.LireAsync(comptoir.Id))!;
        fiche.Actif = false;
        Assert.False((await t.Clients.EnregistrerAsync(fiche)).Ok);
        fiche.Actif = true;
        fiche.Code = "AUTRE";
        Assert.True((await t.Clients.EnregistrerAsync(fiche)).Ok);
        Assert.Equal(DatabaseInitializer.CodeClientComptoir, (await t.Clients.LireAsync(comptoir.Id))!.Code); // le code ne change pas
    }

    [Fact]
    public async Task Creer_une_fiche_complete_avec_parc_et_favoris()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var premium = (await t.Referentiels.ListerModelesAsync()).Single(m => m.Nom == "Premium").Id;
        var filtre = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "F1", Designation = "Filtre", PrixDetail = 1000, PrixGarage = 900 })).Valeur;

        var resultat = await t.Clients.EnregistrerAsync(new ClientFiche
        {
            Type = TypeClient.Transporteur, Nom = "  Transports Hamdi  ", Telephone = "0550 12-34-56", Ville = "Sétif",
            Nif = "001919012345678", NiveauPrix = NiveauPrix.Garage, RemisePct = 5, PlafondCredit = 300_000, DelaiPaiementJours = 30,
            SoldeInitial = 125_000.50m,
            Vehicules = [new(premium, "12345 116 19", "VF622GVA000012345", "P-07", 2008, "DXi11", null)],
            Favoris = [new(filtre)],
        });
        Assert.True(resultat.Ok, resultat.Erreur);

        var fiche = (await t.Clients.LireAsync(resultat.Valeur))!;
        Assert.Equal("1", fiche.Code);
        Assert.Equal("Transports Hamdi", fiche.Nom);
        Assert.Equal(125_000.50m, fiche.Solde);
        Assert.Equal("Renault Trucks Premium", fiche.Vehicules.Single().ModeleNom);
        Assert.Equal("12345 116 19", fiche.Vehicules.Single().Immatriculation);
        Assert.Equal(855m, fiche.Favoris.Single().Prix); // prix garage 900 − 5 %

        var journal = await t.Audit.RechercherAsync();
        Assert.Contains(journal, j => j.Action == AuditActions.ClientCree && j.Details!.Contains("Transports Hamdi"));
        Assert.Contains(journal, j => j.Action == AuditActions.SoldeInitialModifie);
    }

    [Theory]
    [InlineData("hamdi")]         // partie du nom, sans majuscules
    [InlineData("0550123456")]    // téléphone sans espaces
    [InlineData("12-34-56")]      // fin du téléphone écrite autrement
    [InlineData("12345116")]      // immatriculation d'un camion du parc
    [InlineData("1")]             // code (automatique : 1, 2, 3…)
    public async Task Recherche_par_nom_telephone_immatriculation_ou_code(string saisie)
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await t.Clients.EnregistrerAsync(new ClientFiche
        {
            Nom = "Transports Hamdi", Telephone = "0550 12 34 56", Vehicules = [new(null, "12345-116-19", null, null, null, null, null)],
        });
        await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Garage El Amel", Type = TypeClient.Garage, Telephone = "0661 00 00 00" });

        var trouves = await t.Clients.RechercherAsync(new FiltreClients(saisie));
        Assert.Equal("Transports Hamdi", Assert.Single(trouves).Nom);
    }

    [Fact]
    public async Task Les_conditions_du_type_de_client_s_appliquent_et_le_prix_suit()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var tarifs = await t.Clients.LireTarifsAsync();
        tarifs.Pour(TypeClient.Revendeur).RemisePct = 10;
        Assert.True((await t.Clients.EnregistrerTarifsAsync(tarifs)).Ok);
        var conditions = await t.Clients.ConditionsParDefautAsync(TypeClient.Revendeur);
        Assert.Equal(NiveauPrix.Revendeur, conditions.NiveauPrix);
        Assert.Equal(10, conditions.RemisePct);

        var article = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "D1", Designation = "Disque", PrixDetail = 10_000, PrixGarage = 9_000, PrixRevendeur = 8_000,
        })).Valeur;
        var sansGarage = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "D2", Designation = "Disque 2", PrixDetail = 5_000 })).Valeur;

        // Un vendeur crée un revendeur : les conditions du type sont appliquées d'office.
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        var revendeur = await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Pièces Auto Est", Type = TypeClient.Revendeur });
        Assert.True(revendeur.Ok, revendeur.Erreur);
        Assert.Equal(7_200, await t.Clients.PrixPourClientAsync(article, revendeur.Valeur)); // 8 000 − 10 %
        Assert.Equal(4_500, await t.Clients.PrixPourClientAsync(sansGarage, revendeur.Valeur)); // pas de prix revendeur → prix détail
        var comptoir = (await t.Clients.RechercherAsync(new FiltreClients("comptoir"))).Single().Id;
        Assert.Equal(10_000, await t.Clients.PrixPourClientAsync(article, comptoir));
    }

    [Fact]
    public async Task Un_vendeur_cree_des_clients_mais_ne_touche_pas_aux_conditions_ni_aux_soldes()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);

        Assert.False((await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "X", PlafondCredit = 50_000 })).Ok);
        Assert.False((await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "X", SoldeInitial = 1_000 })).Ok);
        var id = (await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Chauffeur Ali", Telephone = "0770 11 22 33" })).Valeur;

        var fiche = (await t.Clients.LireAsync(id))!;
        fiche.Telephone = "0770 99 88 77";
        Assert.True((await t.Clients.EnregistrerAsync(fiche)).Ok); // l'identité, oui
        fiche.Bloque = true;
        Assert.False((await t.Clients.EnregistrerAsync(fiche)).Ok); // le blocage, non
        Assert.False((await t.Clients.EnregistrerTarifsAsync(new TarifsClients())).Ok);
    }

    [Fact]
    public async Task Les_changements_de_conditions_sont_audites_a_part()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Clients.EnregistrerAsync(new ClientFiche { Nom = "Garage Nour", Type = TypeClient.Garage })).Valeur;
        var fiche = (await t.Clients.LireAsync(id))!;
        fiche.PlafondCredit = 100_000;
        fiche.Bloque = true;
        fiche.SoldeInitial = -2_000; // avoir en faveur du client
        fiche.Ville = "Batna";
        Assert.True((await t.Clients.EnregistrerAsync(fiche)).Ok);

        var journal = await t.Audit.RechercherAsync();
        var conditions = Assert.Single(journal, j => j.Action == AuditActions.ConditionsClientModifiees);
        Assert.Contains("Plafond", conditions.Details);
        Assert.Contains("Bloqué non → oui", conditions.Details);
        Assert.Contains(journal, j => j.Action == AuditActions.SoldeInitialModifie && j.Details!.Contains("-2"));
        Assert.Contains(journal, j => j.Action == AuditActions.ClientModifie && j.Details!.Contains("Adresse"));
    }

    [Theory]
    [InlineData("", "nom")]
    [InlineData("A", "remise")]
    public async Task Saisies_invalides(string nom, string motAttendu)
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var resultat = await t.Clients.EnregistrerAsync(new ClientFiche { Nom = nom, RemisePct = 150 });
        Assert.False(resultat.Ok);
        Assert.Contains(motAttendu, resultat.Erreur, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Code_client_unique()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.True((await t.Clients.EnregistrerAsync(new ClientFiche { Code = "C1", Nom = "Un" })).Ok);
        Assert.False((await t.Clients.EnregistrerAsync(new ClientFiche { Code = "c1", Nom = "Deux" })).Ok);
    }
}

public class FournisseurTests
{
    [Fact]
    public async Task Fiche_fournisseur_et_articles_fournis()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var local = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "Sétif Pièces", Telephone = "036 11 22 33", SoldeInitial = 80_000 })).Valeur;
        var import = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "Truck Parts GmbH", Pays = "Allemagne", EstImport = true, Devise = "eur" })).Valeur;
        Assert.Equal("1", (await t.Fournisseurs.LireAsync(local))!.Code);
        Assert.Equal("EUR", (await t.Fournisseurs.LireAsync(import))!.Devise);

        var article = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "KIT-EMB", Designation = "Kit embrayage" })).Valeur;
        Assert.True((await t.Fournisseurs.EnregistrerArticleAsync(local, article, "SP-4410", 52_000, 2, prefere: false)).Ok);
        Assert.True((await t.Fournisseurs.EnregistrerArticleAsync(import, article, "3400 700 434", 48_000, 30, prefere: true)).Ok);

        var fournisseurs = await t.Fournisseurs.FournisseursDeLArticleAsync(article);
        Assert.Equal(2, fournisseurs.Count);
        Assert.Equal("Truck Parts GmbH", fournisseurs[0].FournisseurNom); // le préféré en premier, un seul préféré
        Assert.Single(fournisseurs, f => f.Prefere);
        Assert.Equal(1, (await t.Fournisseurs.RechercherAsync(new FiltreFournisseurs("setif"))).Single().NombreArticles);

        // La référence du fournisseur retrouve l'article.
        Assert.Equal("KIT-EMB", Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("SP4410"))).Code);

        Assert.True((await t.Fournisseurs.RetirerArticleAsync(local, article)).Ok);
        Assert.Single(await t.Fournisseurs.ArticlesDuFournisseurAsync(import));
        Assert.Empty(await t.Fournisseurs.ArticlesDuFournisseurAsync(local));
    }

    [Fact]
    public async Task LireResumeAsync_retrouve_un_fournisseur_meme_classe_apres_beaucoup_d_autres()
    {
        // Régression : l'écran d'achat chargeait le fournisseur choisi via une liste plafonnée et triée par nom ; un
        // fournisseur classé après le plafond (ex. « kamel amer » après des milliers d'autres) était perdu. LireResumeAsync
        // le retrouve par son identifiant, quel que soit le nombre de fournisseurs.
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        for (var i = 0; i < 60; i++) await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = $"AAA Fournisseur {i:00}" });
        var id = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "kamel amer", SoldeInitial = 12_500 })).Valeur;

        var resume = await t.Fournisseurs.LireResumeAsync(id);
        Assert.NotNull(resume);
        Assert.Equal("kamel amer", resume!.Nom);
        Assert.Equal(12_500, resume.Solde);
        Assert.Null(await t.Fournisseurs.LireResumeAsync(999_999));
    }

    [Fact]
    public async Task Prix_d_achat_caches_et_solde_protege_pour_le_magasinier()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var frs = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "Fournisseur A" })).Valeur;
        var article = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "A", Designation = "A" })).Valeur;
        await t.Fournisseurs.EnregistrerArticleAsync(frs, article, "R1", 1_000, null, true);

        await t.ConnecterAvecRoleAsync(RoleCodes.Magasinier);
        Assert.Null(Assert.Single(await t.Fournisseurs.ArticlesDuFournisseurAsync(frs)).DernierPrix);
        Assert.True((await t.Fournisseurs.EnregistrerArticleAsync(frs, article, "R1-B", 5, null, true)).Ok);
        var fiche = (await t.Fournisseurs.LireAsync(frs))!;
        fiche.SoldeInitial = 999;
        Assert.False((await t.Fournisseurs.EnregistrerAsync(fiche)).Ok);

        using var db = t.Db();
        var ligne = db.ArticleFournisseurs.Single();
        Assert.Equal(1_000, ligne.DernierPrix); // le prix qu'il ne voit pas n'a pas changé
        Assert.Equal("R1-B", ligne.ReferenceFournisseur);
    }
}

public class ImportTiersTests
{
    private static string Fichier(BaseDeTest t, params object?[][] lignes)
    {
        var chemin = Path.Combine(t.Dossier, $"tiers-{Guid.NewGuid():N}.xlsx");
        using var classeur = new XLWorkbook();
        var feuille = classeur.Worksheets.Add("Feuil1");
        for (var r = 0; r < lignes.Length; r++)
            for (var c = 0; c < lignes[r].Length; c++)
                feuille.Cell(r + 1, c + 1).Value = lignes[r][c] switch
                {
                    null => Blank.Value,
                    double d => d,
                    int i => i,
                    var o => o.ToString(),
                };
        classeur.SaveAs(chemin);
        return chemin;
    }

    [Fact]
    public async Task Import_des_clients_avec_soldes_initiaux()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var chemin = Fichier(t,
            ["Raison sociale", "Type", "Tél", "Wilaya", "NIF", "Plafond de crédit", "Solde", "Bloqué", "Divers"],
            ["Transports Hamdi", "transporteur", "0550 12 34 56", "Sétif", "001919012345678", 300000, "125 000,50", "non", "x"],
            ["Garage El Amel", "Garage", 661000000, "Batna", null, null, -2000, null, null],
            ["Client mystère", "inconnu", null, null, null, null, "beaucoup", "peut-être", null],
            ["Transports Hamdi", null, null, null, null, null, null, null, null]);

        var apercu = (await t.ImportTiers.AnalyserAsync(chemin, TypeTiers.Clients)).Valeur!;
        Assert.Equal(2, apercu.Valides);
        Assert.Equal(3, apercu.Lignes.Single(l => l.Nom == "Client mystère").Erreurs.Count);
        Assert.Contains("ligne 2", apercu.Lignes.Last().ErreursTexte);
        Assert.Equal(123_000.50m, apercu.TotalSoldes);

        var bilan = await t.ImportTiers.ImporterAsync(apercu, mettreAJourExistants: false);
        Assert.True(bilan.Ok, bilan.Erreur);
        Assert.Equal(2, bilan.Valeur!.Crees);

        var hamdi = Assert.Single(await t.Clients.RechercherAsync(new FiltreClients("0550123456")));
        Assert.Equal(TypeClient.Transporteur, hamdi.Type);
        Assert.Equal(NiveauPrix.Garage, hamdi.NiveauPrix); // tarif par défaut du type transporteur
        Assert.Equal(300_000, hamdi.PlafondCredit);
        Assert.Equal(125_000.50m, hamdi.Solde);
        var amel = Assert.Single(await t.Clients.RechercherAsync(new FiltreClients("amel")));
        Assert.Equal(-2_000, amel.Solde);
        Assert.Contains(await t.Audit.RechercherAsync(), j => j.Action == AuditActions.TiersImportes);

        // Réimport : le client est retrouvé par son nom (pas de code dans le fichier) et mis à jour.
        var second = (await t.ImportTiers.AnalyserAsync(Fichier(t, ["Nom", "Solde initial"], ["transports hamdi", 100000]), TypeTiers.Clients)).Valeur!;
        Assert.Equal(1, second.Existants);
        Assert.True((await t.ImportTiers.ImporterAsync(second, mettreAJourExistants: true)).Ok);
        Assert.Equal(100_000, Assert.Single(await t.Clients.RechercherAsync(new FiltreClients("hamdi"))).Solde);
        Assert.Equal(3, (await t.Clients.RechercherAsync(new FiltreClients())).Count); // comptoir + 2, pas de doublon
    }

    [Fact]
    public async Task Import_des_fournisseurs_et_modeles()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var chemin = Path.Combine(t.Dossier, "modele-frs.xlsx");
        ImportTiersService.CreerModele(chemin, TypeTiers.Fournisseurs);
        var modele = (await t.ImportTiers.AnalyserAsync(chemin, TypeTiers.Fournisseurs)).Valeur!;
        Assert.Equal(ImportTiersService.ColonnesFournisseurs.Count, modele.ColonnesReconnues.Count);
        Assert.True(Assert.Single(modele.Lignes).Valide);

        var fichier = Fichier(t,
            ["Code", "Fournisseur", "Pays", "Devise", "Délai de livraison", "Dette"],
            ["F-DE", "Truck Parts GmbH", "Allemagne", "EUR", 30, 0],
            ["F-SE", "Sétif Pièces", "Algérie", null, 2, 80000]);
        var apercu = (await t.ImportTiers.AnalyserAsync(fichier, TypeTiers.Fournisseurs)).Valeur!;
        Assert.True((await t.ImportTiers.ImporterAsync(apercu, false)).Ok);

        var liste = await t.Fournisseurs.RechercherAsync(new FiltreFournisseurs());
        var allemand = liste.Single(f => f.Code == "F-DE");
        Assert.True(allemand.EstImport); // pays étranger → fournisseur import
        Assert.Equal("EUR", allemand.Devise);
        Assert.Equal(80_000, liste.Single(f => f.Code == "F-SE").Solde);
        Assert.False(liste.Single(f => f.Code == "F-SE").EstImport);
    }

    [Fact]
    public async Task Le_vendeur_ne_peut_pas_importer()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.ImportTiers.AnalyserAsync(Fichier(t, ["Nom"], ["X"]), TypeTiers.Clients)).Ok);
    }
}
