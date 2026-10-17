namespace TruckParts.Domain;

/// <summary>
/// Dictionnaire français → arabe de l'interface (fichier Traductions/ar.txt, une ligne « français → arabe »).
/// Une phrase absente reste en français. Les textes saisis (articles, clients…) ne sont jamais traduits.
/// </summary>
public static class Traductions
{
    public const string Separateur = " → ";
    private static readonly Lazy<Dictionary<string, string>> Arabe = new(() => Charger("ar.txt"));

    public static IReadOnlyDictionary<string, string> DictionnaireArabe => Arabe.Value;

    /// <summary>
    /// Corrections du magasin (fichier traductions_ar.txt du dossier de données, même format) : elles remplacent les
    /// traductions livrées, sans rien recompiler. Renvoie le nombre de lignes lues.
    /// </summary>
    public static int AjouterCorrections(string chemin)
    {
        if (!File.Exists(chemin)) return 0;
        var corrections = Lire(File.ReadAllText(chemin));
        foreach (var (francais, arabe) in corrections) Arabe.Value[francais] = arabe;
        return corrections.Count;
    }

    public static string? EnArabe(string? francais) =>
        string.IsNullOrWhiteSpace(francais) ? null : Arabe.Value.TryGetValue(Normaliser(francais), out var a) ? a : null;

    /// <summary>Clé de recherche : espaces de début et de fin retirés, retours à la ligne gardés.</summary>
    public static string Normaliser(string texte) => texte.Trim().Replace("\r\n", "\n");

    private static Dictionary<string, string> Charger(string fichier)
    {
        var assemblage = typeof(Traductions).Assembly;
        var nom = assemblage.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("." + fichier, StringComparison.OrdinalIgnoreCase));
        if (nom is null) return new Dictionary<string, string>();
        using var flux = assemblage.GetManifestResourceStream(nom)!;
        using var lecteur = new StreamReader(flux);
        return Lire(lecteur.ReadToEnd());
    }

    /// <summary>Lit le fichier : « # » commente une ligne, « \n » dans un texte est un retour à la ligne.</summary>
    public static Dictionary<string, string> Lire(string contenu)
    {
        var resultat = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var brute in contenu.Split('\n'))
        {
            var ligne = brute.TrimEnd('\r');
            if (ligne.Length == 0 || ligne.StartsWith('#')) continue;
            var i = ligne.IndexOf(Separateur, StringComparison.Ordinal);
            if (i <= 0) continue;
            var francais = Normaliser(ligne[..i].Replace("\\n", "\n"));
            var arabe = ligne[(i + Separateur.Length)..].Trim().Replace("\\n", "\n");
            if (arabe.Length > 0) resultat[francais] = arabe;
        }
        return resultat;
    }
}
