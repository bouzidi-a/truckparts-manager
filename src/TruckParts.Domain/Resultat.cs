namespace TruckParts.Domain;

/// <summary>Résultat d'une opération : succès, ou échec avec un message en français pour l'utilisateur.</summary>
public sealed record Resultat(bool Ok, string? Erreur)
{
    public static Resultat Succes { get; } = new(true, null);
    public static Resultat Echec(string message) => new(false, message);
}
