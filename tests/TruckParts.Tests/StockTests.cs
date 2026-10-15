using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Etiquettes;
using TruckParts.Services.Stock;
using ZXing;
using ZXing.Common;

namespace TruckParts.Tests;

public class MouvementStockTests
{
    [Fact]
    public async Task Un_ajustement_cree_un_mouvement_et_une_ligne_d_audit()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "B1", Designation = "Ampoule", StockInitial = 10, PrixAchatDernier = 50 })).Valeur;

        var resultat = await t.Stock.AjusterAsync(id, 7, TypeMouvement.Casse, "3 ampoules cassées au déballage");
        Assert.True(resultat.Ok, resultat.Erreur);

        var mouvements = await t.Stock.ListerAsync(new FiltreMouvements(ArticleId: id));
        Assert.Equal(2, mouvements.Count);
        var casse = mouvements[0];
        Assert.Equal(TypeMouvement.Casse, casse.Type);
        Assert.Equal(-3, casse.Quantite);
        Assert.Equal(7, casse.StockApres);
        Assert.Equal(50, casse.CoutUnitaire);
        Assert.Equal(TypeMouvement.StockInitial, mouvements[1].Type);
        Assert.Equal(10, mouvements[1].Quantite);

        Assert.Contains(await t.Audit.RechercherAsync(), j => j.Action == AuditActions.StockAjuste && j.Details!.Contains("10 → 7"));
    }

    [Fact]
    public async Task Ajustements_refuses()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "B1", Designation = "Ampoule", StockInitial = 4 })).Valeur;

        Assert.False((await t.Stock.AjusterAsync(id, 3, TypeMouvement.Inventaire, "  ")).Ok); // motif obligatoire
        Assert.False((await t.Stock.AjusterAsync(id, -1, TypeMouvement.Inventaire, "comptage")).Ok);
        Assert.False((await t.Stock.AjusterAsync(id, 4, TypeMouvement.Inventaire, "comptage")).Ok); // rien ne change
        Assert.False((await t.Stock.AjusterAsync(id, 6, TypeMouvement.Casse, "casse")).Ok); // une casse n'ajoute pas
        Assert.False((await t.Stock.AjusterAsync(id, 6, TypeMouvement.Vente, "vente")).Ok); // les ventes viennent des documents
    }

    [Fact]
    public async Task Sans_le_droit_stock_ajuster_on_ne_touche_pas_au_stock()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "B1", Designation = "Ampoule" })).Valeur;

        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.Stock.AjusterAsync(id, 5, TypeMouvement.Inventaire, "comptage")).Ok);
        using var db = t.Db();
        Assert.Equal(0, db.Articles.Single(a => a.Id == id).StockQte);
        Assert.Empty(db.MouvementsStock);
    }

    [Theory]
    [InlineData(10, 100, 10, 160, 130)]   // (10×100 + 10×160) / 20
    [InlineData(0, 0, 5, 80, 80)]         // premier achat
    [InlineData(-2, 100, 4, 90, 90)]      // un stock négatif ne compte pas
    [InlineData(3, 10, 3, 10.01, 10.01)]  // arrondi au centime : 10,005 → 10,01
    public void Prix_moyen_pondere(decimal stock, decimal pmp, decimal recu, decimal cout, decimal attendu)
    {
        Assert.Equal(attendu, StockService.NouveauPmp(stock, pmp, recu, cout));
    }

    [Fact]
    public async Task Les_quantites_decimales_sont_gardees()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "HUILE", Designation = "Huile 15W40", Unite = "L", StockInitial = 208.5m })).Valeur;
        Assert.True((await t.Stock.AjusterAsync(id, 207.25m, TypeMouvement.Inventaire, "jaugeage du fût")).Ok);
        Assert.Equal(207.25m, (await t.Articles.LireAsync(id))!.StockQte);
    }
}

public class EmplacementTests
{
    [Fact]
    public void Generation_d_une_serie_au_format_A_03_2_05()
    {
        var r = CodesEmplacement.Generer("c", new Plage(1, 12), new Plage(1, 5), new Plage(1, 10));
        Assert.True(r.Ok);
        Assert.Equal(600, r.Valeur!.Count);
        Assert.Equal("C-01-1-01", r.Valeur[0].Code);
        Assert.Equal("C-01-1-02", r.Valeur[1].Code);
        Assert.Equal("C-12-5-10", r.Valeur[^1].Code);

        Assert.Equal(["SOL-01", "SOL-02"], CodesEmplacement.Generer("SOL", new Plage(1, 2)).Valeur!.Select(a => a.Code));
        Assert.Equal("RES-B-02-1", CodesEmplacement.Generer("RES-B", new Plage(2, 2), new Plage(1, 1)).Valeur![0].Code);
        Assert.False(CodesEmplacement.Generer("A", new Plage(5, 1)).Ok);
        Assert.False(CodesEmplacement.Generer("A", new Plage(0, 99), new Plage(0, 9), new Plage(0, 99)).Ok); // trop d'un coup
    }

    [Fact]
    public void Le_depot_principal_et_les_zones_speciales_existent()
    {
        using var t = new BaseDeTest();
        using var db = t.Db();
        Assert.Equal("MAG", db.Depots.Single().Code);
        var nonVendables = db.Zones.Where(z => !z.Vendable).Select(z => z.Code).ToList();
        Assert.Equal(["CON", "QUA", "REC"], nonVendables.Order());
        Assert.Equal(["CON", "QUA", "REC"], db.Emplacements.Select(e => e.Code).ToList().Order());
    }

    [Fact]
    public async Task Creation_en_serie_sans_doublons_et_dans_l_ordre_de_parcours()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var ray = await ArticleTests.ZoneAsync(t, "RAY");

        var premiere = await t.Emplacements.CreerSerieAsync(1, ray, "A", new Plage(1, 2), new Plage(1, 3), null);
        Assert.True(premiere.Ok, premiere.Erreur);
        Assert.Equal(new BilanSerie(6, 0), premiere.Valeur);

        var seconde = await t.Emplacements.CreerSerieAsync(1, ray, "A", new Plage(2, 3), new Plage(1, 3), null);
        Assert.Equal(new BilanSerie(3, 3), seconde.Valeur);

        var liste = await t.Emplacements.ListerAsync(texte: "a-0");
        Assert.Equal(9, liste.Count);
        Assert.True(liste.Single(e => e.Code == "A-03-1").OrdreParcours > liste.Single(e => e.Code == "A-01-3").OrdreParcours);
        Assert.Contains(await t.Audit.RechercherAsync(), j => j.Action == AuditActions.EmplacementsCrees && j.Details!.Contains("A-01-1"));
    }

    [Fact]
    public async Task Controle_des_articles_sans_emplacement_et_desactivation_protegee()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var sol = await ArticleTests.ZoneAsync(t, "SOL");
        var id = (await t.Emplacements.CreerAsync(1, sol, "sol-04")).Valeur;
        await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "T1", Designation = "Tambour", EmplacementPrincipal = "SOL-04" });
        await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "T2", Designation = "Tambour sans place", StockInitial = 1 });

        Assert.Equal("T2", Assert.Single(await t.Emplacements.ArticlesSansEmplacementAsync()).Code);
        Assert.Equal("T1", Assert.Single(await t.Emplacements.ContenuAsync(id)).Code);
        Assert.False((await t.Emplacements.ModifierAsync(id, sol, 10, actif: false, null, null)).Ok);
        Assert.False((await t.Emplacements.CreerAsync(1, sol, "SOL-04")).Ok);
    }
}

public class DroitsEtape2Tests
{
    [Fact]
    public void Une_base_de_l_etape_1_donne_les_nouveaux_droits_aux_roles_livres()
    {
        using var t = new BaseDeTest();
        using (var db = t.Db())
        {
            // Simule une base créée à l'étape 1 : le gérant n'a pas « articles.gerer », la base ne connaît pas les droits.
            var gerant = db.Roles.Include(r => r.Permissions).Single(r => r.Code == RoleCodes.Gerant);
            gerant.Permissions.RemoveAll(p => p.Permission is Permissions.ArticlesGerer or Permissions.ArticlesImporter);
            // Choix de l'administrateur à garder : le gérant n'a plus le droit d'ajuster le stock.
            gerant.Permissions.RemoveAll(p => p.Permission == Permissions.StockAjuster);
            db.Parametres.Remove(db.Parametres.Single(p => p.Cle == DatabaseInitializer.CleDroitsConnus));
            db.SaveChanges();
        }

        using (var db = t.Db()) DatabaseInitializer.Initialiser(db);

        using var verif = t.Db();
        var droits = verif.Roles.Include(r => r.Permissions).ToList()
            .ToDictionary(r => r.Code, r => r.Permissions.Select(p => p.Permission).ToHashSet());
        Assert.Contains(Permissions.ArticlesGerer, droits[RoleCodes.Gerant]);
        Assert.Contains(Permissions.ArticlesImporter, droits[RoleCodes.Gerant]);
        Assert.DoesNotContain(Permissions.StockAjuster, droits[RoleCodes.Gerant]);
        Assert.Equal([Permissions.TiersGerer, Permissions.VentesVendre], droits[RoleCodes.Vendeur].Order());
    }
}

public class ImportArticlesTests
{
    private static string Fichier(BaseDeTest t, params object?[][] lignes)
    {
        var chemin = Path.Combine(t.Dossier, $"import-{Guid.NewGuid():N}.xlsx");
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
    public async Task Import_complet_avec_familles_marques_emplacements_et_stock()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var chemin = Fichier(t,
            ["Liste des articles du magasin"],
            ["Code", "Désignation", "Famille", "Sous famille", "Marque", "Réf. OE", "Marque OE", "Équivalences", "Prix vente", "Prix d'achat", "Qté", "Emplacement", "État", "Colonne perso"],
            ["FH-001", "Filtre à huile", "Filtration", "Filtres à huile", "Mann-Filter", 7420541379, "Renault Trucks", "HU 12 140 x; W 950/26", "2 400,50 DA", 1500, 12, "A-03-2-05", "neuf", "x"],
            ["EMB-1", "Kit embrayage", "Embrayage", null, "Sachs", "50 01 866 352", "Renault Trucks", null, 72000, 50000, 2, "SOL-04", "échange std", null],
            ["", "", "", "", "", "", "", "", "", "", "", "", "", ""],
            ["BAD-1", "Ligne fausse", null, null, null, null, null, null, "abc", null, null, null, "cassé", null],
            ["FH-001", "Doublon", null, null, null, null, null, null, null, null, null, null, null, null]);

        var analyse = await t.Import.AnalyserAsync(chemin);
        Assert.True(analyse.Ok, analyse.Erreur);
        var apercu = analyse.Valeur!;
        Assert.Equal(4, apercu.Lignes.Count); // la ligne vide est sautée
        Assert.Equal(2, apercu.Valides);
        Assert.Equal(2, apercu.EnErreur);
        Assert.Contains("Colonne perso", apercu.ColonnesIgnorees);
        var mauvaise = apercu.Lignes.Single(l => l.Code == "BAD-1");
        Assert.Equal(2, mauvaise.Erreurs.Count); // prix et état
        Assert.Contains("ligne 3", apercu.Lignes.Last().ErreursTexte);

        var import = await t.Import.ImporterAsync(apercu, mettreAJourExistants: false);
        Assert.True(import.Ok, import.Erreur);
        Assert.Equal(2, import.Valeur!.Crees);
        Assert.Equal(2, import.Valeur.MouvementsStock);
        Assert.Equal(2, import.Valeur.EmplacementsCrees);

        // La pièce est trouvée par une équivalence, avec son emplacement et son stock.
        var trouve = Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("w950/26")));
        Assert.Equal("FH-001", trouve.Code);
        Assert.Equal("A-03-2-05", trouve.Emplacement);
        Assert.Equal(12, trouve.Stock);
        Assert.Equal(2400.50m, trouve.PrixDetail);
        Assert.Equal("7420541379", trouve.RefOE);
        Assert.Equal("Filtres à huile", trouve.Famille);

        using var db = t.Db();
        var kit = db.Articles.Include(a => a.MarqueFabricant).Single(a => a.Code == "EMB-1");
        Assert.Equal(EtatArticle.EchangeStandard, kit.Etat);
        Assert.Equal(50000, kit.Pmp);
        Assert.Equal("Sachs", kit.MarqueFabricant!.Nom);
        Assert.Equal("SOL", db.Emplacements.Include(e => e.Zone).Single(e => e.Code == "SOL-04").Zone.Code);
        Assert.Equal(2, db.MouvementsStock.Count(m => m.Type == TypeMouvement.StockInitial));
        Assert.Contains(await t.Audit.RechercherAsync(), j => j.Action == AuditActions.ArticlesImportes);
    }

    [Fact]
    public async Task Reimport_met_a_jour_prix_et_stock_par_un_ajustement()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        string[] entetes = ["Code", "Désignation", "Prix détail", "Stock", "Emplacement"];
        var premier = (await t.Import.AnalyserAsync(Fichier(t, entetes, ["P-1", "Plaquette", 3000, 8, "B-01"]))).Valeur!;
        Assert.True((await t.Import.ImporterAsync(premier, false)).Ok);

        var second = (await t.Import.AnalyserAsync(Fichier(t, entetes, ["p-1", null, 3200, 6, "B-02"]))).Valeur!;
        Assert.Equal(1, second.Existants);
        var ignore = await t.Import.ImporterAsync(second, mettreAJourExistants: false);
        Assert.False(ignore.Ok); // rien à faire sans mise à jour

        var maj = await t.Import.ImporterAsync(second, mettreAJourExistants: true);
        Assert.True(maj.Ok, maj.Erreur);
        Assert.Equal(1, maj.Valeur!.MisAJour);

        var article = Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("P-1")));
        Assert.Equal("Plaquette", article.Designation); // cellule vide : valeur gardée
        Assert.Equal(3200, article.PrixDetail);
        Assert.Equal(6, article.Stock);
        Assert.Equal("B-02", article.Emplacement);
        var mouvements = await t.Stock.ListerAsync(new FiltreMouvements(ArticleId: article.Id));
        Assert.Equal(TypeMouvement.Ajustement, mouvements[0].Type);
        Assert.Equal(-2, mouvements[0].Quantite);
    }

    [Fact]
    public async Task Fichier_sans_en_tetes_ou_mauvais_format()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.False((await t.Import.AnalyserAsync(Fichier(t, ["a", "b"], ["1", "2"]))).Ok);
        var csv = Path.Combine(t.Dossier, "liste.csv");
        await File.WriteAllTextAsync(csv, "Code;Désignation");
        Assert.Contains(".xlsx", (await t.Import.AnalyserAsync(csv)).Erreur);
    }

    [Fact]
    public async Task Le_modele_excel_est_relu_par_l_import()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var chemin = Path.Combine(t.Dossier, "modele.xlsx");
        ImportArticlesService.CreerModele(chemin);
        var apercu = (await t.Import.AnalyserAsync(chemin)).Valeur!;
        Assert.Equal(ImportArticlesService.Colonnes.Count, apercu.ColonnesReconnues.Count);
        Assert.True(Assert.Single(apercu.Lignes).Valide);
    }

    [Fact]
    public async Task Sans_le_droit_d_importer_rien_n_est_lu()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAvecRoleAsync(RoleCodes.Magasinier);
        Assert.False((await t.Import.AnalyserAsync(Fichier(t, ["Code", "Désignation"], ["X", "Y"]))).Ok);
    }

    [Theory]
    [InlineData("1 250,50", 1250.50)]
    [InlineData("1250.5", 1250.5)]
    [InlineData("1.250,50", 1250.50)]
    [InlineData("1,250.50", 1250.50)]
    [InlineData("2 400 DA", 2400.0)]
    [InlineData("abc", null)]
    public void Lecture_des_nombres_ecrits_a_la_main(string texte, double? attendu)
    {
        Assert.Equal(attendu is null ? null : (decimal)attendu, ImportArticlesService.LireNombre(texte));
    }
}

public class EtiquetteTests
{
    /// <summary>Dessine les modules en image puis relit le code-barres comme le ferait un scanner.</summary>
    private static Result? Lire(CodeBarresEncode code)
    {
        const int largeurModule = 3, hauteur = 40, marge = 10;
        var largeur = code.Modules.Length * largeurModule + 2 * marge;
        var pixels = new byte[largeur * hauteur];
        Array.Fill(pixels, (byte)255);
        for (var y = 0; y < hauteur; y++)
            for (var m = 0; m < code.Modules.Length; m++)
                if (code.Modules[m])
                    for (var k = 0; k < largeurModule; k++) pixels[y * largeur + marge + m * largeurModule + k] = 0;
        var source = new RGBLuminanceSource(pixels, largeur, hauteur, RGBLuminanceSource.BitmapFormat.Gray8);
        return new MultiFormatReader().decode(new BinaryBitmap(new HybridBinarizer(source)));
    }

    [Theory]
    [InlineData("A-03-2-05", BarcodeFormat.CODE_128)]
    [InlineData("ART-000123", BarcodeFormat.CODE_128)]
    [InlineData("4006381333931", BarcodeFormat.EAN_13)]
    public void Le_code_barres_genere_se_relit(string texte, BarcodeFormat format)
    {
        var resultat = Lire(CodesBarres.Encoder(texte));
        Assert.NotNull(resultat);
        Assert.Equal(texte, resultat.Text);
        Assert.Equal(format, resultat.BarcodeFormat);
    }

    [Theory]
    [InlineData("4006381333931", true)]
    [InlineData("4006381333932", false)]
    [InlineData("400638133393", false)]
    public void Cle_de_controle_EAN13(string texte, bool valide) => Assert.Equal(valide, CodesBarres.EstEan13(texte));

    [Fact]
    public async Task Etiquettes_article_et_emplacement()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var sol = await ArticleTests.ZoneAsync(t, "SOL");
        var emplacement = (await t.Emplacements.CreerAsync(1, sol, "SOL-04")).Valeur;
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "TAM-1", Designation = "Tambour de frein arrière Renault Premium 410 mm", EmplacementPrincipal = "SOL-04", PrixDetail = 18_000,
            References = [new(TypeReference.OE, "Renault Trucks", "5010216300")],
        })).Valeur;

        var etiquettes = await t.Etiquettes.ArticlesAsync([(id, 3)]);
        Assert.Equal(3, etiquettes.Count);
        var e = etiquettes[0];
        Assert.Equal("SOL-04", e.Emplacement);
        Assert.Equal("5010216300", e.RefOE);
        Assert.True(e.Designation.Length <= EtiquetteService.LongueurDesignation);
        Assert.Equal("TAM-1", e.CodeBarres.Texte);

        var rayon = Assert.Single(await t.Etiquettes.EmplacementsAsync([emplacement]));
        Assert.Equal("SOL-04", Lire(rayon.CodeBarres)!.Text);
    }
}
