using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Achats;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Tiers;

namespace TruckParts.Tests;

public class TarifsFournisseursTests
{
    private static string Fichier(BaseDeTest t, params object?[][] lignes)
    {
        var chemin = Path.Combine(t.Dossier, $"catalogue-{Guid.NewGuid():N}.xlsx");
        using var classeur = new XLWorkbook();
        var feuille = classeur.Worksheets.Add("Tarif");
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

    private sealed record Magasin(int Fournisseur, int Filtre, int Kit, int Plaquette1, int Plaquette2);

    private static async Task<Magasin> MagasinAsync(BaseDeTest t)
    {
        await t.ConnecterAdminAsync();
        var fournisseur = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "Trucks Parts Europe", EstImport = true, Devise = "EUR", Pays = "France" })).Valeur;
        var filtre = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "FH-001", Designation = "Filtre à huile", PrixDetail = 1_000, References = [new ReferenceSaisie(TypeReference.OE, "Renault Trucks", "74 20 541 379")],
        })).Valeur;
        var kit = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "EMB-430", Designation = "Kit d'embrayage", PrixDetail = 40_000 })).Valeur;
        Assert.True((await t.Fournisseurs.EnregistrerArticleAsync(fournisseur, kit, "TPE-500", 200, null, true)).Ok);
        var p1 = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "PL-1", Designation = "Plaquettes Textar", References = [new ReferenceSaisie(TypeReference.OE, "Volvo", "21496550")] })).Valeur;
        var p2 = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "PL-2", Designation = "Plaquettes Knorr", References = [new ReferenceSaisie(TypeReference.OE, "Volvo", "21496550")] })).Valeur;
        return new Magasin(fournisseur, filtre, kit, p1, p2);
    }

    [Fact]
    public async Task Catalogue_en_euros_rapproche_met_a_jour_les_prix_et_cree_les_articles_choisis()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var chemin = Fichier(t,
            ["Réf", "Libellé", "Marque", "Réf OE", "Prix net", "Remise"],
            ["TPE-500", "Kit embrayage Ø430", "Sachs", "5001866352", 220, 0],
            ["TPE-FH", "Filtre à huile DXi11", "Mann-Filter", "7420541379", 4, 0],
            ["FH001", "Filtre huile", null, null, 3.5, 0],
            ["TPE-PL", "Plaquettes avant", "Textar", "21496550", 30, 10],
            ["TPE-NEW", "Courroie d'alternateur", "Gates", "20466446; 20 466 447", 12, 0],
            [null, "Sans référence", null, null, 5, 0],
            ["TPE-500", "En double", null, null, 1, 0]);

        var analyse = await t.Tarifs.AnalyserAsync(m.Fournisseur, chemin, 148.5m);
        Assert.True(analyse.Ok, analyse.Erreur);
        var a = analyse.Valeur!;
        Assert.Equal(2, a.EnErreur);
        Correspondance Statut(string reference) => a.Lignes.First(l => l.Reference == reference).Correspondance;
        Assert.Equal(Correspondance.Liee, Statut("TPE-500"));
        Assert.Equal(Correspondance.ParOE, Statut("TPE-FH"));
        Assert.Equal(Correspondance.ParReference, Statut("FH001")); // notre code FH-001
        Assert.Equal(Correspondance.Ambigue, Statut("TPE-PL"));
        Assert.Equal(Correspondance.Nouvelle, Statut("TPE-NEW"));
        var kit = a.Lignes.First(l => l.Reference == "TPE-500");
        Assert.Equal(200, kit.AncienPrix);
        Assert.Equal(10, kit.Evolution);
        Assert.Equal(27, a.Lignes.First(l => l.Reference == "TPE-PL").Prix); // remise déduite
        Assert.Equal(2, a.Lignes.First(l => l.Reference == "TPE-NEW").ReferencesOE.Count);

        a.Lignes.First(l => l.Reference == "TPE-NEW").Creer = true;
        var bilan = await t.Tarifs.AppliquerAsync(a, new OptionsTarif(CoefficientDetail: 1.4m));
        Assert.True(bilan.Ok, bilan.Erreur);
        Assert.Equal(new BilanTarif(5, 3, 2, 1), bilan.Valeur);

        await using (var db = t.Db())
        {
            Assert.Equal(220, (await db.ArticleFournisseurs.SingleAsync(x => x.ArticleId == m.Kit)).DernierPrix);
            var lienFiltre = await db.ArticleFournisseurs.SingleAsync(x => x.ArticleId == m.Filtre);
            Assert.Equal(("TPE-FH", 4m), (lienFiltre.ReferenceFournisseur, lienFiltre.DernierPrix));
            var nouveau = await db.Articles.Include(x => x.References).Include(x => x.MarqueFabricant).SingleAsync(x => x.Designation == "Courroie d'alternateur");
            Assert.Equal(1_782, nouveau.PrixAchatDernier);   // 12 € × 148,5
            Assert.Equal(2_495, nouveau.PrixDetail);         // × 1,4, arrondi
            Assert.Equal("Gates", nouveau.MarqueFabricant!.Nom);
            Assert.Equal(3, nouveau.References.Count);       // la référence du fournisseur et les deux OE
            Assert.Equal(0, nouveau.StockQte);
            Assert.False(await db.ArticleFournisseurs.AnyAsync(x => x.ArticleId == m.Plaquette1 || x.ArticleId == m.Plaquette2)); // ambigu : pas de lien
        }
        Assert.Single(await t.Articles.RechercherAsync(new FiltreArticles("20466447")));

        // Comparaison : par le numéro OE, on trouve aussi la ligne rapprochée par notre code ; la moins chère d'abord.
        var offres = await t.Tarifs.OffresAsync("7420541379");
        Assert.Equal(["FH001", "TPE-FH"], offres.Select(o => o.Reference));
        Assert.Equal(519.75m, offres[0].PrixDA);
        Assert.Equal("FH-001", offres[0].ArticleCode);
        Assert.Equal(2, (await t.Tarifs.OffresArticleAsync(m.Filtre)).Count);
        Assert.Contains(await t.Tarifs.OffresAsync("plaquettes avant"), o => o.Reference == "TPE-PL");

        // Le kit coûte maintenant 220 € × 148,5 = 32 670 DA pour un prix détail de 40 000 : 18,3 % de marge.
        var alerte = Assert.Single(await t.Tarifs.AlertesMargeAsync(20));
        Assert.Equal(("EMB-430", 18.3m), (alerte.Code, alerte.MargePct));

        // Un nouveau catalogue remplace le précédent.
        var second = await t.Tarifs.AnalyserAsync(m.Fournisseur, Fichier(t, ["Référence", "Prix"], ["TPE-500", 230]), 150);
        Assert.True((await t.Tarifs.AppliquerAsync(second.Valeur!, new OptionsTarif())).Ok);
        var resume = Assert.Single(await t.Tarifs.ListerAsync());
        Assert.Equal((1, 1, 150m), (resume.Lignes, resume.Rapprochees, resume.TauxChange));
        Assert.Empty(await t.Tarifs.OffresAsync("TPE-FH"));
    }

    [Fact]
    public async Task Fichier_sans_prix_et_droits()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var sansPrix = await t.Tarifs.AnalyserAsync(m.Fournisseur, Fichier(t, ["Référence", "Désignation"], ["A1", "Pièce"]), 148.5m);
        Assert.False(sansPrix.Ok);
        Assert.Contains("prix", sansPrix.Erreur);
        Assert.False((await t.Tarifs.AnalyserAsync(m.Fournisseur, Fichier(t, ["Référence", "Prix"], ["A1", 3]), 0)).Ok); // taux manquant pour l'euro

        await t.ConnecterAvecRoleAsync(RoleCodes.Magasinier); // achats mais pas les prix d'achat
        Assert.False((await t.Tarifs.AnalyserAsync(m.Fournisseur, Fichier(t, ["Référence", "Prix"], ["A1", 3]), 148.5m)).Ok);
    }
}
