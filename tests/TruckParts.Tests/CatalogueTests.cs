using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;

namespace TruckParts.Tests;

public class NormalisationTests
{
    [Theory]
    [InlineData("51.05501-7174", "51055017174")]
    [InlineData("51 05501 7174", "51055017174")]
    [InlineData("hu 12/140 x", "HU12140X")]
    [InlineData("  7420541379 ", "7420541379")]
    [InlineData("é-12", "E12")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Un_numero_est_compare_sans_separateurs_et_en_majuscules(string? numero, string attendu)
    {
        Assert.Equal(attendu, Normalisation.Reference(numero));
    }

    [Fact]
    public void Un_texte_est_compare_sans_accents_ni_espaces_multiples()
    {
        Assert.Equal("DISQUE D'EMBRAYAGE Ø430", Normalisation.Texte("  Disque   d'embrayage  ø430 "));
        Assert.Equal("ELECTRICITE", Normalisation.Texte("Électricité"));
    }
}

public class MontantsTests
{
    [Fact]
    public async Task Les_montants_sont_stockes_en_centimes_entiers_et_relus_exactement()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "P1", Designation = "Plaquette", PrixDetail = 2400.5m, PrixGarage = 2199.99m, PrixRevendeur = 0.005m,
        })).Valeur;

        using var db = t.Db();
        var connexion = db.Database.GetDbConnection();
        connexion.Open();
        using var commande = connexion.CreateCommand();
        commande.CommandText = t.EstPostgres
            ? $"SELECT \"PrixDetail\", \"PrixGarage\", \"PrixRevendeur\", 'integer' FROM \"Articles\" WHERE \"Id\" = {id} AND pg_typeof(\"PrixDetail\") = 'bigint'::regtype"
            : $"SELECT PrixDetail, PrixGarage, PrixRevendeur, typeof(PrixDetail) FROM Articles WHERE Id = {id}";
        using (var lecteur = commande.ExecuteReader())
        {
            Assert.True(lecteur.Read());
            Assert.Equal(240050L, lecteur.GetInt64(0));
            Assert.Equal(219999L, lecteur.GetInt64(1));
            Assert.Equal(1L, lecteur.GetInt64(2)); // 0,005 DA arrondi au centime supérieur
            Assert.Equal("integer", lecteur.GetString(3));
        }

        var article = db.Articles.Single(a => a.Id == id);
        Assert.Equal(2400.50m, article.PrixDetail);
        Assert.Equal(2199.99m, article.PrixGarage);
    }

    [Fact]
    public async Task SQLite_sait_additionner_et_trier_les_prix()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        foreach (var (code, prix) in new[] { ("A", 1000.10m), ("B", 999.95m), ("C", 12000m) })
            Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche { Code = code, Designation = code, PrixDetail = prix })).Ok);

        using var db = t.Db();
        Assert.Equal(new[] { "B", "A", "C" }, db.Articles.OrderBy(a => a.PrixDetail).Select(a => a.Code).ToArray());
        Assert.Equal(14000.05m, db.Articles.Sum(a => a.PrixDetail));
    }
}

public class ReferentielTests
{
    [Fact]
    public void Les_familles_et_vehicules_de_depart_sont_crees()
    {
        using var t = new BaseDeTest();
        using var db = t.Db();
        Assert.Contains(db.Familles, f => f.Nom == "Freinage");
        var renault = db.MarquesVehicules.Include(m => m.Modeles).Single(m => m.Nom == "Renault Trucks");
        Assert.Contains(renault.Modeles, m => m.Nom == "Premium");
        Assert.Contains(db.MarquesVehicules, m => m.Nom == "MAN");
    }

    [Fact]
    public async Task Sous_famille_doublons_et_suppression_protegee()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var freinage = (await t.Referentiels.ListerFamillesAsync()).Single(f => f.Nom == "Freinage").Id;

        var plaquettes = await t.Referentiels.CreerFamilleAsync("Plaquettes", freinage);
        Assert.True(plaquettes.Ok, plaquettes.Erreur);
        Assert.False((await t.Referentiels.CreerFamilleAsync("plaquettes", freinage)).Ok);
        Assert.False((await t.Referentiels.CreerFamilleAsync("Trop profond", plaquettes.Valeur)).Ok);
        Assert.Contains(await t.Referentiels.ListerFamillesAsync(), f => f.NomComplet == "Freinage › Plaquettes");

        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "PL1", Designation = "Plaquette", FamilleId = plaquettes.Valeur })).Ok);
        Assert.False((await t.Referentiels.SupprimerFamilleAsync(freinage)).Ok); // a des sous-familles
        Assert.False((await t.Referentiels.SupprimerFamilleAsync(plaquettes.Valeur)).Ok); // utilisée par un article
    }

    [Fact]
    public async Task Un_vendeur_ne_peut_pas_modifier_les_referentiels()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.Referentiels.CreerMarqueFabricantAsync("ZF")).Ok);
        Assert.False((await t.Articles.EnregistrerAsync(new ArticleFiche { Designation = "X" })).Ok);
    }

    [Fact]
    public async Task Modele_de_camion_unique_par_marque_et_audit()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var volvo = (await t.Referentiels.ListerMarquesVehiculesAsync()).Single(m => m.Nom == "Volvo").Id;
        var fh16 = await t.Referentiels.EnregistrerModeleAsync(null, volvo, "FH16", "D16", "750 ch");
        Assert.True(fh16.Ok, fh16.Erreur);
        Assert.False((await t.Referentiels.EnregistrerModeleAsync(null, volvo, "fh16", null, null)).Ok);
        Assert.Contains(await t.Referentiels.ListerModelesAsync(volvo), m => m.NomComplet == "Volvo FH16 (D16)");
        Assert.Contains(await t.Audit.RechercherAsync(), j => j.Action == AuditActions.ReferentielModifie && j.Details!.Contains("FH16"));
    }
}

public class ArticleTests
{
    [Fact]
    public async Task Creer_relire_et_modifier_une_fiche_complete()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var premium = (await t.Referentiels.ListerModelesAsync()).Single(m => m.Nom == "Premium").Id;
        var zf = (await t.Referentiels.CreerMarqueFabricantAsync("Sachs")).Valeur;
        await t.Emplacements.CreerSerieAsync(1, await ZoneAsync(t, "RAY"), "A", new Plage(3, 3), new Plage(2, 2), new Plage(5, 5));

        var fiche = new ArticleFiche
        {
            Code = " emb-430 ", Designation = "Kit d'embrayage Ø430", MarqueFabricantId = zf, Etat = EtatArticle.EchangeStandard,
            PrixAchatDernier = 50_000, PrixDetail = 72_000, PrixGarage = 68_000, PrixRevendeur = 65_000, MontantConsigne = 8_000,
            StockMin = 1, StockMax = 4, StockInitial = 2, GarantieMois = 6, EmplacementPrincipal = "a-03-2-05",
            References =
            [
                new(TypeReference.OE, "Renault Trucks", "50 01 866 352"),
                new(TypeReference.Aftermarket, "Sachs", "3400 700 434"),
            ],
            Compatibilites = [new(premium, 1996, 2013, "DXi11")],
        };
        var creation = await t.Articles.EnregistrerAsync(fiche);
        Assert.True(creation.Ok, creation.Erreur);

        var relue = (await t.Articles.LireAsync(creation.Valeur))!;
        Assert.Equal("EMB-430", relue.Code);
        Assert.Equal(2, relue.StockQte);
        Assert.Equal(50_000, relue.Pmp);
        Assert.Equal("A-03-2-05", relue.EmplacementPrincipal);
        Assert.Equal(2, relue.References.Count);
        Assert.Equal("Renault Trucks Premium", relue.Compatibilites.Single().ModeleNom);

        relue.PrixDetail = 75_000;
        relue.References.RemoveAt(1);
        Assert.True((await t.Articles.EnregistrerAsync(relue)).Ok);
        var apres = (await t.Articles.LireAsync(creation.Valeur))!;
        Assert.Equal(75_000, apres.PrixDetail);
        Assert.Single(apres.References);
        Assert.Equal(2, apres.StockQte); // modifier la fiche ne touche jamais au stock

        var journal = await t.Audit.RechercherAsync();
        Assert.Contains(journal, j => j.Action == AuditActions.ArticleCree);
        Assert.Contains(journal, j => j.Action == AuditActions.PrixModifies && j.Details!.Contains("Prix détail"));
        Assert.Contains(journal, j => j.Action == AuditActions.ArticleModifie && j.Details!.Contains("Références"));
    }

    [Fact]
    public async Task Code_automatique_et_code_unique()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var auto = await t.Articles.EnregistrerAsync(new ArticleFiche { Designation = "Ampoule 24V" });
        Assert.True(auto.Ok, auto.Erreur);
        Assert.Equal("ART-000001", (await t.Articles.LireAsync(auto.Valeur))!.Code);

        await t.CreerArticleAsync("F-100", "Filtre");
        var doublon = await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "f-100", Designation = "Autre" });
        Assert.False(doublon.Ok);
        Assert.Contains("déjà utilisé", doublon.Erreur);
    }

    [Theory]
    [InlineData("", "désignation")]
    [InlineData("OK", "négatifs")]
    public async Task Les_saisies_invalides_sont_refusees(string designation, string motAttendu)
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var resultat = await t.Articles.EnregistrerAsync(new ArticleFiche { Designation = designation, PrixDetail = -1 });
        Assert.False(resultat.Ok);
        Assert.Contains(motAttendu, resultat.Erreur);
    }

    [Fact]
    public async Task Reference_en_double_et_consigne_hors_echange_refuses()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.False((await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Designation = "X", References = [new(TypeReference.OE, "MAN", "51.05501-7174"), new(TypeReference.OE, "MAN", "51055017174")],
        })).Ok);
        Assert.False((await t.Articles.EnregistrerAsync(new ArticleFiche { Designation = "X", MontantConsigne = 100 })).Ok);
    }

    [Fact]
    public async Task Un_emplacement_tape_qui_n_existe_pas_est_cree()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var r = await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Designation = "Filtre", StockInitial = 3, EmplacementPrincipal = "a-19", EmplacementsSecondaires = ["RES-07", "Z099"],
        });
        Assert.True(r.Ok, r.Erreur);
        var fiche = (await t.Articles.LireAsync(r.Valeur))!;
        Assert.Equal("A019", fiche.EmplacementPrincipal);
        Assert.Equal(["RES-07", "Z099"], fiche.EmplacementsSecondaires.Order());
        Assert.Equal(3, fiche.StockQte);
        Assert.Equal("A019", Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("filtre"))).Emplacement);

        // Le même emplacement tapé une seconde fois n'est pas recréé ; un autre article peut l'utiliser.
        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche { Designation = "Joint", EmplacementPrincipal = "a 019" })).Ok);
        using var db = t.Db();
        Assert.Equal(1, db.Emplacements.Count(e => e.Code == "A019"));
        Assert.Equal("019", db.Emplacements.Single(e => e.Code == "A019").Travee);
        Assert.False((await t.Articles.EnregistrerAsync(new ArticleFiche { Designation = "X", EmplacementPrincipal = new string('A', 40) })).Ok);
    }

    [Fact]
    public async Task Un_kit_ne_peut_pas_se_contenir_lui_meme()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var disque = await t.CreerArticleAsync("DISQUE", "Disque d'embrayage");
        var mecanisme = await t.CreerArticleAsync("MECA", "Mécanisme d'embrayage");
        var kit = await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "KIT", Designation = "Kit embrayage", EstKit = true, Composants = [new(disque, 1), new(mecanisme, 1)],
        });
        Assert.True(kit.Ok, kit.Erreur);

        // Le disque devient un kit qui contiendrait le kit : boucle refusée.
        var boucle = await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Id = disque, Code = "DISQUE", Designation = "Disque", EstKit = true, Composants = [new(kit.Valeur, 1)],
        });
        Assert.False(boucle.Ok);

        var relu = (await t.Articles.LireAsync(kit.Valeur))!;
        relu.Composants = [new(disque, 2)];
        Assert.True((await t.Articles.EnregistrerAsync(relu)).Ok);
        Assert.Equal(2, (await t.Articles.LireAsync(kit.Valeur))!.Composants.Single().Quantite);
    }

    [Fact]
    public async Task Les_prix_d_achat_sont_caches_a_qui_n_a_pas_le_droit()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "A1", Designation = "Courroie", PrixAchatDernier = 900 })).Valeur;

        await t.ConnecterAvecRoleAsync(RoleCodes.Magasinier);
        var fiche = (await t.Articles.LireAsync(id))!;
        Assert.Null(fiche.PrixAchatDernier);
        Assert.Null(fiche.Pmp);

        // Le magasinier modifie la fiche : le prix d'achat qu'il ne voit pas reste intact.
        fiche.Designation = "Courroie d'alternateur";
        Assert.True((await t.Articles.EnregistrerAsync(fiche)).Ok);
        using var db = t.Db();
        Assert.Equal(900, db.Articles.Single(a => a.Id == id).PrixAchatDernier);
    }

    [Fact]
    public async Task Deplacer_l_emplacement_principal_vers_un_ancien_secondaire()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await t.Emplacements.CreerSerieAsync(1, await ZoneAsync(t, "RAY"), "B", new Plage(1, 2), null, null);
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "T1", Designation = "Tambour", EmplacementPrincipal = "B001", EmplacementsSecondaires = ["B002"],
        })).Valeur;

        var fiche = (await t.Articles.LireAsync(id))!;
        fiche.EmplacementPrincipal = "B002";
        fiche.EmplacementsSecondaires = ["B001"];
        Assert.True((await t.Articles.EnregistrerAsync(fiche)).Ok);

        var relue = (await t.Articles.LireAsync(id))!;
        Assert.Equal("B002", relue.EmplacementPrincipal);
        Assert.Equal(["B001"], relue.EmplacementsSecondaires);
    }

    internal static async Task<int> ZoneAsync(BaseDeTest t, string code) =>
        (await t.Emplacements.ListerZonesAsync()).Single(z => z.Code == code).Id;
}

public class RechercheTests
{
    private static async Task<BaseDeTest> CatalogueAsync()
    {
        var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var premium = (await t.Referentiels.ListerModelesAsync()).Single(m => m.Nom == "Premium").Id;
        var tgx = (await t.Referentiels.ListerModelesAsync()).Single(m => m.Nom == "TGX").Id;
        var filtration = (await t.Referentiels.ListerFamillesAsync()).Single(f => f.Nom == "Filtration").Id;
        var huile = (await t.Referentiels.CreerFamilleAsync("Filtres à huile", filtration)).Valeur;
        await t.Emplacements.CreerSerieAsync(1, await ArticleTests.ZoneAsync(t, "RAY"), "A", new Plage(3, 3), new Plage(2, 2), new Plage(5, 5));

        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "FH-001", Designation = "Filtre à huile", FamilleId = huile, StockInitial = 5, EmplacementPrincipal = "A-03-2-05",
            CodeBarres = "4011558012347",
            References = [new(TypeReference.OE, "Renault Trucks", "74 20 541 379"), new(TypeReference.Aftermarket, "Mann", "HU 12 140 x")],
            Compatibilites = [new(premium, null, null, null)],
        })).Ok);
        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "FH-002", Designation = "Filtre à huile MAN", FamilleId = huile,
            References = [new(TypeReference.OE, "MAN", "51.05501-7174")],
            Compatibilites = [new(tgx, 2007, null, null)],
        })).Ok);
        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "7420541", Designation = "Disque d'embrayage", StockInitial = 1,
        })).Ok);
        Assert.True((await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "OLD", Designation = "Filtre ancien", Actif = false })).Ok);
        return t;
    }

    [Theory]
    [InlineData("51.05501-7174")]
    [InlineData("51055017174")]
    [InlineData("51 05501 7174")]
    [InlineData("055017")]
    public async Task Un_numero_est_trouve_quelle_que_soit_l_ecriture(string saisie)
    {
        using var t = await CatalogueAsync();
        var resultats = await t.Articles.RechercherAsync(new FiltreArticles(saisie));
        Assert.Equal("FH-002", Assert.Single(resultats).Code);
    }

    [Fact]
    public async Task La_reponse_dit_ou_est_la_piece_et_son_stock()
    {
        using var t = await CatalogueAsync();
        var r = Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("HU12140X")));
        Assert.Equal("FH-001", r.Code);
        Assert.Equal("A-03-2-05", r.Emplacement);
        Assert.Equal(5, r.Stock);
        Assert.Equal("74 20 541 379", r.RefOE);
        Assert.Equal("Filtres à huile", r.Famille);
    }

    [Fact]
    public async Task Correspondance_exacte_en_premier()
    {
        using var t = await CatalogueAsync();
        // « 7420541 » est le code exact d'un article et le début de la référence OE d'un autre.
        var resultats = await t.Articles.RechercherAsync(new FiltreArticles("7420541"));
        Assert.Equal(["7420541", "FH-001"], resultats.Select(r => r.Code));
    }

    [Fact]
    public async Task Code_barres_scanne()
    {
        using var t = await CatalogueAsync();
        Assert.Equal("FH-001", Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("4011558012347"))).Code);
    }

    [Fact]
    public async Task Mots_de_la_designation_dans_n_importe_quel_ordre_et_sans_accents()
    {
        using var t = await CatalogueAsync();
        var resultats = await t.Articles.RechercherAsync(new FiltreArticles("HUILE filtre a"));
        Assert.Equal(["FH-001", "FH-002"], resultats.Select(r => r.Code).Order());
        Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("embrayage disque")));
        Assert.Empty(await t.Articles.RechercherAsync(new FiltreArticles("ancien")));
        Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("ancien", InclureInactifs: true)));
    }

    [Fact]
    public async Task Filtres_famille_camion_et_stock()
    {
        using var t = await CatalogueAsync();
        var filtration = (await t.Referentiels.ListerFamillesAsync()).Single(f => f.Nom == "Filtration").Id;
        var man = (await t.Referentiels.ListerMarquesVehiculesAsync()).Single(m => m.Nom == "MAN").Id;
        var premium = (await t.Referentiels.ListerModelesAsync()).Single(m => m.Nom == "Premium").Id;

        Assert.Equal(2, (await t.Articles.RechercherAsync(new FiltreArticles(FamilleId: filtration))).Count); // sous-familles incluses
        Assert.Equal("FH-002", Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles(MarqueVehiculeId: man))).Code);
        Assert.Equal("FH-001", Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("filtre", ModeleVehiculeId: premium))).Code);
        Assert.Equal(["7420541", "FH-001"], (await t.Articles.RechercherAsync(new FiltreArticles(EnStockSeulement: true))).Select(r => r.Code).Order());
    }

    [Fact]
    public async Task Chaque_mot_cherche_aussi_la_famille_la_marque_le_camion_et_l_emplacement()
    {
        using var t = await CatalogueAsync();
        var bosch = (await t.Referentiels.CreerMarqueFabricantAsync("Bosch")).Valeur;
        var disque = (await t.Articles.RechercherAsync(new FiltreArticles("disque"))).Single();
        var fiche = (await t.Articles.LireAsync(disque.Id))!;
        fiche.MarqueFabricantId = bosch;
        Assert.True((await t.Articles.EnregistrerAsync(fiche)).Ok);

        async Task<string[]> Codes(string texte) =>
            (await t.Articles.RechercherAsync(new FiltreArticles(texte))).Select(r => r.Code).Order().ToArray();

        Assert.Equal(["FH-001", "FH-002"], await Codes("filtration"));      // famille parente : sous-familles comprises
        Assert.Equal(["7420541"], await Codes("bosch"));                    // marque du fabricant
        Assert.Equal(["7420541"], await Codes("embrayage BOSCH"));          // mots mélangés
        Assert.Equal(["FH-002"], await Codes("tgx"));                       // camion compatible
        Assert.Equal(["FH-001"], await Codes("filtre premium"));
        Assert.Equal(["FH-001"], await Codes("A3"));                        // emplacement A-03-2-05
        Assert.Equal(["FH-001"], await Codes("a-03-2"));
        Assert.Equal(["FH-001"], await Codes("huile a03"));
        Assert.Empty(await Codes("A4"));
    }

    [Theory]
    [InlineData("a19", "A019")]
    [InlineData("A-19", "A019")]
    [InlineData("a 019", "A019")]
    [InlineData("B5", "B005")]
    [InlineData("A-03-2-05", "A-03-2-05")]
    [InlineData("REC", "REC")]
    [InlineData("CPT-01-3", "CPT-01-3")]
    [InlineData("A1234", "A1234")]
    public void Un_rayon_simple_est_une_lettre_et_trois_chiffres(string saisie, string attendu) =>
        Assert.Equal(attendu, CodesEmplacement.Simplifier(saisie));

    [Fact]
    public void Une_serie_simple_donne_A001_A002()
    {
        Assert.Equal(["A001", "A002", "A003"], CodesEmplacement.Generer("a", new Plage(1, 3)).Valeur!.Select(x => x.Code));
        Assert.Equal("C120", CodesEmplacement.Generer("C", new Plage(120, 120)).Valeur![0].Code);
        Assert.False(CodesEmplacement.Generer("A", new Plage(1, 1000)).Ok);
    }

    [Theory]
    [InlineData("A-19-2-05", "A19", true)]
    [InlineData("A-19-2-05", "a-19", true)]
    [InlineData("A-19-2-05", "A-19-2", true)]
    [InlineData("A-03-1", "A3", true)]
    [InlineData("A-13-1", "A3", false)]
    [InlineData("A-19-2-05", "B19", false)]
    [InlineData("CPT-01-3", "CPT1", true)]
    [InlineData("REC", "rec", true)]
    [InlineData("A-19", "FILTRE", false)]
    [InlineData("A-19", "A", false)]
    public void Un_emplacement_se_tape_avec_ou_sans_tirets_ni_zeros(string code, string saisie, bool attendu) =>
        Assert.Equal(attendu, ArticleService.EmplacementCorrespond(code, saisie));

    [Fact]
    public async Task Recherche_rapide_sur_un_gros_catalogue()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        using (var db = t.Db())
        {
            for (var i = 0; i < 20_000; i++)
            {
                var numero = $"{i:D6}-{i % 97:D2}";
                db.Articles.Add(new Article
                {
                    Code = $"C{i:D6}", CodeNormalise = $"C{i:D6}", Designation = $"Pièce {i}", DesignationRecherche = $"PIECE {i}",
                    References = [new ArticleReference { Type = TypeReference.OE, Numero = numero, NumeroNormalise = Normalisation.Reference(numero) }],
                });
            }
            db.SaveChanges();
        }

        var chrono = System.Diagnostics.Stopwatch.StartNew();
        var resultats = await t.Articles.RechercherAsync(new FiltreArticles("019999-17"));
        chrono.Stop();
        Assert.Equal("C019999", resultats[0].Code);
        Assert.True(chrono.Elapsed < TimeSpan.FromSeconds(3), $"Recherche trop lente : {chrono.Elapsed}");
    }
}
