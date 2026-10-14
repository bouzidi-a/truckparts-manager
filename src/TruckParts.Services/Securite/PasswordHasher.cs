using System.Security.Cryptography;

namespace TruckParts.Services.Securite;

/// <summary>
/// Empreinte des mots de passe avec PBKDF2-HMAC-SHA256 et un sel aléatoire.
/// Format stocké : PBKDF2-SHA256$iterations$sel$empreinte (Base64).
/// </summary>
public sealed class PasswordHasher(int iterations = PasswordHasher.IterationsParDefaut)
{
    public const int IterationsParDefaut = 600_000;
    private const string Prefixe = "PBKDF2-SHA256";
    private const int TailleSel = 16;
    private const int TailleEmpreinte = 32;

    public string Hacher(string motDePasse)
    {
        var sel = RandomNumberGenerator.GetBytes(TailleSel);
        var empreinte = Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, iterations, HashAlgorithmName.SHA256, TailleEmpreinte);
        return $"{Prefixe}${iterations}${Convert.ToBase64String(sel)}${Convert.ToBase64String(empreinte)}";
    }

    public bool Verifier(string motDePasse, string stocke)
    {
        var parties = stocke.Split('$');
        if (parties.Length != 4 || parties[0] != Prefixe || !int.TryParse(parties[1], out var iter) || iter <= 0)
            return false;

        try
        {
            var sel = Convert.FromBase64String(parties[2]);
            var attendue = Convert.FromBase64String(parties[3]);
            var calculee = Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, iter, HashAlgorithmName.SHA256, attendue.Length);
            return CryptographicOperations.FixedTimeEquals(calculee, attendue);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public static class ReglesMotDePasse
{
    public const int LongueurMinimale = 6;

    /// <summary>Retourne un message d'erreur, ou null si le mot de passe est acceptable.</summary>
    public static string? Verifier(string? motDePasse, string nomUtilisateur)
    {
        if (string.IsNullOrWhiteSpace(motDePasse) || motDePasse.Length < LongueurMinimale)
            return $"Le mot de passe doit contenir au moins {LongueurMinimale} caractères.";
        if (string.Equals(motDePasse.Trim(), nomUtilisateur.Trim(), StringComparison.OrdinalIgnoreCase))
            return "Le mot de passe ne doit pas être identique au nom d'utilisateur.";
        return null;
    }
}
