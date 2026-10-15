namespace TruckParts.Domain;

/// <summary>Résultat d'une opération : succès, ou échec avec un message en français pour l'utilisateur.</summary>
public sealed record Resultat(bool Ok, string? Erreur)
{
    public static Resultat Succes { get; } = new(true, null);
    public static Resultat Echec(string message) => new(false, message);
}

/// <summary>Résultat d'une opération qui renvoie aussi une valeur en cas de succès (ex. l'identifiant créé).</summary>
public sealed record Resultat<T>(bool Ok, string? Erreur, T? Valeur)
{
    public static Resultat<T> Succes(T valeur) => new(true, null, valeur);
    public static Resultat<T> Echec(string message) => new(false, message, default);

    public static implicit operator Resultat(Resultat<T> r) => new(r.Ok, r.Erreur);
}
