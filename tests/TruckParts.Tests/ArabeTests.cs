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

public class InterfaceArabeTests
{
    [Fact]
    public void Le_dictionnaire_arabe_est_charge()
    {
        Assert.True(Traductions.DictionnaireArabe.Count > 1000);
        Assert.Equal("حفظ", Traductions.EnArabe("Enregistrer"));
        Assert.Equal("حفظ", Traductions.EnArabe("  Enregistrer "));
        Assert.Null(Traductions.EnArabe("Texte inconnu de l'interface"));
        Assert.Equal("الرقم التسلسلي (اختياري) · الأشهر (فارغ: مدة بطاقة القطعة)", Traductions.EnArabe("N° de série (facultatif) · mois (vide : durée de la fiche article)"));
    }

    /// <summary>Chaque texte écrit dans une vue a sa traduction : un nouvel écran oublié fait échouer ce test.</summary>
    [Fact]
    public void Tous_les_textes_des_vues_sont_traduits()
    {
        var racine = new DirectoryInfo(AppContext.BaseDirectory);
        while (racine is not null && !File.Exists(Path.Combine(racine.FullName, "TruckParts.sln"))) racine = racine.Parent;
        Assert.NotNull(racine);
        var vues = Directory.EnumerateFiles(Path.Combine(racine!.FullName, "src", "TruckParts.App"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));
        var attribut = new System.Text.RegularExpressions.Regex(@"\b(Text|Content|Header|Title|ToolTip|Indice|TexteVide)=""([^""]*)""");
        var manquants = new SortedSet<string>();
        var lus = 0;
        foreach (var vue in vues)
            foreach (System.Text.RegularExpressions.Match m in attribut.Matches(File.ReadAllText(vue)))
            {
                var texte = System.Net.WebUtility.HtmlDecode(m.Groups[2].Value).Trim();
                if (texte.Length == 0 || texte.StartsWith('{') || !texte.Any(char.IsLetter)) continue;
                if (System.Text.RegularExpressions.Regex.IsMatch(texte, "^[A-Z0-9_./-]{1,4}$")) continue; // F2, OK, DA…
                lus++;
                if (Traductions.EnArabe(texte) is null) manquants.Add($"{Path.GetFileName(vue)} : {texte}");
            }
        // Garde-fou : une expression mal écrite ne trouverait aucun texte et le test passerait sans rien vérifier.
        Assert.True(lus > 1000, $"Seulement {lus} textes lus dans les vues.");
        Assert.True(manquants.Count == 0, "Textes sans traduction arabe (src/TruckParts.Domain/Traductions/ar.txt) :\n" + string.Join("\n", manquants));
    }
}

public class DictionnaireArabeTests
{
    /// <summary>Une même phrase deux fois : la dernière écraserait l'autre sans qu'on le voie (ex. un titre du menu).</summary>
    [Fact]
    public void Aucune_phrase_francaise_en_double()
    {
        var racine = new DirectoryInfo(AppContext.BaseDirectory);
        while (racine is not null && !File.Exists(Path.Combine(racine.FullName, "TruckParts.sln"))) racine = racine.Parent;
        var lignes = File.ReadAllLines(Path.Combine(racine!.FullName, "src", "TruckParts.Domain", "Traductions", "ar.txt"))
            .Where(l => !l.StartsWith('#') && l.Contains(Traductions.Separateur))
            .Select(l => Traductions.Normaliser(l[..l.IndexOf(Traductions.Separateur, StringComparison.Ordinal)]));
        var doublons = lignes.GroupBy(l => l).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(doublons.Count == 0, "En double : " + string.Join(", ", doublons));
    }
}
