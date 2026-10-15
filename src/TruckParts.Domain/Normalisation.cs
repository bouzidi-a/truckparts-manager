using System.Globalization;
using System.Text;

namespace TruckParts.Domain;

/// <summary>Mise en forme des textes pour la recherche (docs/03 M1 — règles de recherche).</summary>
public static class Normalisation
{
    /// <summary>
    /// Numéro de pièce comparable : sans espace ni séparateur (. - / etc.), en majuscules, sans accents.
    /// « 51.05501-7174 » et « 51 05501 7174 » donnent « 51055017174 ».
    /// </summary>
    public static string Reference(string? numero)
    {
        if (string.IsNullOrEmpty(numero)) return "";
        var sb = new StringBuilder(numero.Length);
        foreach (var c in SansAccents(numero))
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
        return sb.ToString();
    }

    /// <summary>Texte libre comparable : majuscules sans accents, espaces simples (« Disque d'embrayage » → « DISQUE D'EMBRAYAGE »).</summary>
    public static string Texte(string? texte)
    {
        if (string.IsNullOrWhiteSpace(texte)) return "";
        var mots = SansAccents(texte).ToUpperInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', mots);
    }

    /// <summary>Nom de colonne ou de libellé réduit à ses lettres et chiffres (« Réf. OE » → « REFOE »).</summary>
    public static string Cle(string? texte) => Reference(texte);

    /// <summary>Seulement les chiffres d'un numéro de téléphone (« +213 550 12-34-56 » → « 213550123456 »).</summary>
    public static string Chiffres(string? texte) => string.Concat((texte ?? "").Where(char.IsAsciiDigit));

    public static string SansAccents(string texte)
    {
        var decompose = texte.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decompose.Length);
        foreach (var c in decompose)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
