using TruckParts.Domain;

namespace TruckParts.Tests;

public class MontantEnLettresArabeTests
{
    [Theory]
    [InlineData(0, "صفر")]
    [InlineData(5, "خمسة")]
    [InlineData(11, "أحد عشر")]
    [InlineData(20, "عشرون")]
    [InlineData(25, "خمسة وعشرون")]
    [InlineData(100, "مائة")]
    [InlineData(200, "مائتان")]
    [InlineData(305, "ثلاثمائة وخمسة")]
    [InlineData(999, "تسعمائة وتسعة وتسعون")]
    [InlineData(1000, "ألف")]
    [InlineData(2000, "ألفان")]
    [InlineData(3000, "ثلاثة آلاف")]
    [InlineData(10_000, "عشرة آلاف")]
    [InlineData(11_000, "أحد عشر ألفا")]
    [InlineData(25_300, "خمسة وعشرون ألفا وثلاثمائة")]
    [InlineData(100_000, "مائة ألف")]
    [InlineData(105_000, "مائة وخمسة آلاف")]
    [InlineData(1_000_000, "مليون")]
    [InlineData(2_500_000, "مليونان وخمسمائة ألف")]
    [InlineData(3_000_000, "ثلاثة ملايين")]
    [InlineData(1_000_000_000, "مليار")]
    public void Nombres(long n, string attendu) => Assert.Equal(attendu, MontantEnLettresArabe.Nombre(n));

    [Theory]
    [InlineData("1", "دينار جزائري واحد")]
    [InlineData("2", "ديناران جزائريان")]
    [InlineData("25300", "خمسة وعشرون ألفا وثلاثمائة دينار جزائري")]
    [InlineData("1500.50", "ألف وخمسمائة دينار جزائري وخمسون سنتيم")]
    [InlineData("0.05", "صفر دينار جزائري وخمسة سنتيم")]
    public void Montants(string montant, string attendu) =>
        Assert.Equal(attendu, MontantEnLettresArabe.Ecrire(decimal.Parse(montant, System.Globalization.CultureInfo.InvariantCulture)));
}

public class FactureBilingueTests
{
    [Fact]
    public void Facture_bilingue_avec_le_magasin_le_titre_et_le_montant_en_arabe()
    {
        var societe = MiseEnPageTests.Societe();
        societe.RaisonSocialeArabe = "شركة قطع غيار الوزن الثقيل";
        var donnees = TruckParts.Services.Impression.DonneesImpression.Exemple(TruckParts.Domain.Impression.TypeModele.Facture, societe, 2);
        var modele = TruckParts.Services.Impression.ModelesDepart.Creer(TruckParts.Domain.Impression.TypeModele.Facture, TruckParts.Services.Impression.ModelesDepart.Bilingue);
        var page = TruckParts.Services.Impression.MiseEnPage.Composer(modele, donnees).Single();
        var textes = page.Formes.OfType<TruckParts.Services.Impression.FormeTexte>().Select(f => f.Texte).ToList();

        Assert.Contains(textes, t => t.Contains("— فاتورة"));
        Assert.Contains("شركة قطع غيار الوزن الثقيل", textes);
        Assert.Contains(textes, t => t.StartsWith("Désignation\nالتعيين"));
        Assert.Contains(textes, t => t.StartsWith("NET À PAYER — الصافي للدفع"));
        var montant = MontantEnLettresArabe.Ecrire(donnees.MontantLettres!.Value);
        Assert.Contains($"أوقفت هذه الفاتورة عند مبلغ: {montant}.", textes);
        Assert.Contains(page.Formes.OfType<TruckParts.Services.Impression.FormeTexte>(), f => f.Style.DroiteAGauche);
    }
}
