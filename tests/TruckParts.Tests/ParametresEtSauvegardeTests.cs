using Microsoft.Data.Sqlite;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services;

namespace TruckParts.Tests;

public class ParametresServiceTests
{
    [Fact]
    public async Task Les_imprimantes_sont_propres_a_chaque_poste()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        // Un autre PC a déjà choisi ses imprimantes dans la section commune.
        Assert.True((await t.Parametres.EnregistrerAsync(ClesParametres.ModelesImpression, new ModelesImpression { CouleurPrincipale = "#185FA5" })).Ok);
        await using (var db = t.Db())
        {
            var p = db.Parametres.Single(x => x.Cle == ClesParametres.ModelesImpression);
            p.Valeur = p.Valeur!.Replace("\"ImprimanteA4\":null", "\"ImprimanteA4\":\"HP Bureau\"");
            db.Parametres.Remove(db.Parametres.Single(x => x.Cle == ClesParametres.Imprimantes(AuditService.Poste)));
            await db.SaveChangesAsync();
        }
        Assert.Equal("HP Bureau", (await t.Parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression)).ImprimanteA4); // rien choisi ici

        var reglages = await t.Parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        reglages.ImprimanteA4 = "Canon Comptoir";
        reglages.CouleurPrincipale = "#A51818";
        Assert.True((await t.Parametres.EnregistrerAsync(ClesParametres.ModelesImpression, reglages)).Ok);

        var relus = await t.Parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        Assert.Equal("Canon Comptoir", relus.ImprimanteA4);
        Assert.Equal("#A51818", relus.CouleurPrincipale); // le reste est commun à tous les postes
        await using var verif = t.Db();
        Assert.Contains("HP Bureau", verif.Parametres.Single(x => x.Cle == ClesParametres.ModelesImpression).Valeur); // l'autre PC garde la sienne
    }

    [Fact]
    public async Task Sans_parametres_enregistres_on_obtient_l_algerie_sans_tva()
    {
        using var t = new BaseDeTest();
        var fiscalite = await t.Parametres.LireAsync<FiscaliteInfo>(ClesParametres.Fiscalite);

        Assert.Equal("DZ", fiscalite.Pays);
        Assert.Equal("DA", fiscalite.Devise);
        Assert.Equal(RegimeFiscal.SansTva, fiscalite.Regime);
        Assert.False(fiscalite.DroitTimbreActif);
    }

    [Fact]
    public async Task La_societe_est_enregistree_relue_et_tracee()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var societe = new SocieteInfo { RaisonSociale = "SARL Exemple Pièces PL", Nif = "000000000000000", Ville = "Sétif" };

        Assert.True((await t.Parametres.EnregistrerAsync(ClesParametres.Societe, societe)).Ok);
        var relue = await t.Parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);

        Assert.Equal("SARL Exemple Pièces PL", relue.RaisonSociale);
        Assert.Equal("Sétif", relue.Ville);
        var journal = await t.Audit.RechercherAsync();
        var ligne = Assert.Single(journal, j => j.Action == AuditActions.ParametresModifies);
        Assert.Contains("RaisonSociale", ligne.Details);
        Assert.Contains("Nif", ligne.Details);
    }

    [Fact]
    public async Task Sans_le_droit_on_ne_peut_pas_modifier_la_societe()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await AuthServiceTests.CreerVendeurAsync(t, "karim");
        await t.Auth.DeconnecterAsync();
        await t.Auth.ConnecterAsync("karim", "vendeur-123");

        var resultat = await t.Parametres.EnregistrerAsync(ClesParametres.Societe, new SocieteInfo { RaisonSociale = "Pirate" });

        Assert.False(resultat.Ok);
        Assert.Equal("", (await t.Parametres.LireAsync<SocieteInfo>(ClesParametres.Societe)).RaisonSociale);
    }
}

public class SauvegardeServiceTests
{
    [Fact]
    public async Task Une_sauvegarde_est_une_copie_lisible_de_la_base()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();

        var chemin = await t.Sauvegardes.CreerAsync("test");

        Assert.True(File.Exists(chemin));
        using var connexion = new SqliteConnection($"Data Source={chemin};Pooling=False");
        connexion.Open();
        using var commande = connexion.CreateCommand();
        commande.CommandText = "SELECT COUNT(*) FROM Utilisateurs";
        Assert.Equal(1L, (long)commande.ExecuteScalar()!);
    }

    [Fact]
    public async Task La_sauvegarde_automatique_n_est_faite_qu_une_fois_par_jour()
    {
        using var t = new BaseDeTest();

        Assert.NotNull(await t.Sauvegardes.SauvegardeQuotidienneAsync());
        t.Horloge.Avancer(TimeSpan.FromHours(3));
        Assert.Null(await t.Sauvegardes.SauvegardeQuotidienneAsync());
        t.Horloge.Avancer(TimeSpan.FromDays(1));
        Assert.NotNull(await t.Sauvegardes.SauvegardeQuotidienneAsync());

        Assert.Equal(2, t.Sauvegardes.Lister(await t.Sauvegardes.LireConfigAsync()).Count);
    }

    [Fact]
    public async Task Seules_les_dernieres_sauvegardes_sont_conservees()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.True((await t.Parametres.EnregistrerAsync(ClesParametres.Sauvegarde, new SauvegardeConfig { NombreAConserver = 3 })).Ok);

        for (var i = 0; i < 5; i++)
        {
            await t.Sauvegardes.CreerAsync("test");
            t.Horloge.Avancer(TimeSpan.FromMinutes(1));
        }

        var fichiers = t.Sauvegardes.Lister(await t.Sauvegardes.LireConfigAsync());
        Assert.Equal(3, fichiers.Count);
        Assert.Equal(new DateTime(2026, 10, 14, 9, 4, 0), fichiers[0].Date);
    }

    [Fact]
    public async Task Une_restauration_programmee_remplace_la_base_au_demarrage_suivant()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var sauvegarde = await t.Sauvegardes.CreerAsync("avant ajout");
        await AuthServiceTests.CreerVendeurAsync(t, "karim");
        Assert.Equal(2, (await t.Utilisateurs.ListerAsync()).Count);

        if (t.EstPostgres)
        {
            // Serveur : la restauration est immédiate, après une sauvegarde de sécurité.
            Assert.False((await t.Sauvegardes.ProgrammerRestaurationAsync(sauvegarde)).Ok);
            Assert.True((await t.Sauvegardes.RestaurerSurServeurAsync(sauvegarde)).Ok);
            Assert.Single(await t.Utilisateurs.ListerAsync());
            Assert.Equal(2, t.Sauvegardes.Lister(await t.Sauvegardes.LireConfigAsync()).Count);
            return;
        }
        Assert.True((await t.Sauvegardes.ProgrammerRestaurationAsync(sauvegarde)).Ok);
        Assert.True(SauvegardeService.AppliquerRestaurationEnAttente(t.Chemins));

        Assert.Single(await t.Utilisateurs.ListerAsync());
        Assert.False(File.Exists(t.Chemins.CheminRestaurationEnAttente));
        Assert.Single(Directory.GetFiles(t.Chemins.DossierDonnees, "avant_restauration_*.db"));
    }

    [Fact]
    public async Task Un_fichier_qui_n_est_pas_une_base_est_refuse_a_la_restauration()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var faux = Path.Combine(t.Dossier, "faux.db");
        await File.WriteAllTextAsync(faux, "ceci n'est pas une base");

        Assert.False((await t.Sauvegardes.ProgrammerRestaurationAsync(faux)).Ok);
        Assert.False(SauvegardeService.AppliquerRestaurationEnAttente(t.Chemins));
    }
}

public class NumerotationServiceTests
{
    [Fact]
    public async Task Les_numeros_se_suivent_sans_trou_et_repartent_a_un_chaque_annee()
    {
        using var t = new BaseDeTest();

        Assert.Equal("FA-2026-00001", await t.Numerotation.ProchainNumeroAsync("FA", 2026));
        Assert.Equal("FA-2026-00002", await t.Numerotation.ProchainNumeroAsync("FA", 2026));
        Assert.Equal("BL-2026-00001", await t.Numerotation.ProchainNumeroAsync("BL", 2026));
        Assert.Equal("FA-2027-00001", await t.Numerotation.ProchainNumeroAsync("FA", 2027));
    }
}
