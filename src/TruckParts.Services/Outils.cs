namespace TruckParts.Services;

internal static class Outils
{
    /// <summary>Texte facultatif saisi : null s'il est vide, sinon sans espaces autour.</summary>
    public static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();
}
