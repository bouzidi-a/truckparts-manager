using System.Security.Cryptography;
using System.Text;

namespace TruckParts.Domain;

/// <summary>
/// Activation par poste : chaque PC a un code (tiré de l'identifiant de son Windows) ; la clé d'activation est la
/// signature de ce code par la clé secrète du vendeur (générateur de clés, hors du dépôt). Le programme ne contient que
/// la clé publique : il vérifie une clé mais ne peut pas en fabriquer. Une clé ne vaut que pour le PC de son code.
/// </summary>
public static class Licence
{
    /// <summary>Clé publique du vendeur (ECDSA P-256, SubjectPublicKeyInfo en base 64).</summary>
    public const string ClePublique =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE7jcyqByh7FuiSU/2itKSTYrF/gG0DQknmaLFPjWnIXZRjaZqwbX7DRB/QeK9Kw3Inu9E5atDKfwQ08N5AcTl2Q==";

    private const string Prefixe = "TruckParts-Licence-v1|";
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // base 32 de Crockford : sans I, L, O, U

    /// <summary>Code du poste à donner au vendeur : 16 caractères en 4 groupes (ABCD-EFGH-JKMN-PQRS).</summary>
    public static string CodePoste(string identifiantMachine)
    {
        var empreinte = SHA256.HashData(Encoding.UTF8.GetBytes("TruckParts|" + identifiantMachine.Trim().ToUpperInvariant()));
        return Grouper(Base32(empreinte.AsSpan(0, 10)), 4);
    }

    /// <summary>Clé d'activation du poste (générateur de clés du vendeur, et tests).</summary>
    public static string Signer(string codePoste, ECDsa cleSecrete) =>
        Grouper(Base32(cleSecrete.SignData(Message(codePoste), HashAlgorithmName.SHA256)), 5);

    /// <summary>Vrai si la clé a été faite pour ce code de poste par le détenteur de la clé secrète.</summary>
    public static bool Verifier(string codePoste, string? cle, string clePublique = ClePublique)
    {
        if (string.IsNullOrWhiteSpace(cle) || DeBase32(Normaliser(cle)) is not { Length: 64 } signature) return false;
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(clePublique), out _);
            return ecdsa.VerifyData(Message(codePoste), signature, HashAlgorithmName.SHA256);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>Majuscules, sans tirets ni espaces ; O lu comme 0, I et L comme 1 (dictée au téléphone).</summary>
    public static string Normaliser(string texte)
    {
        var sb = new StringBuilder(texte.Length);
        foreach (var c in texte.ToUpperInvariant())
        {
            var lu = c switch { 'O' => '0', 'I' or 'L' => '1', _ => c };
            if (Alphabet.Contains(lu)) sb.Append(lu);
        }
        return sb.ToString();
    }

    private static byte[] Message(string codePoste) => Encoding.UTF8.GetBytes(Prefixe + Normaliser(codePoste));

    private static string Grouper(string texte, int taille) =>
        string.Join("-", Enumerable.Range(0, (texte.Length + taille - 1) / taille)
            .Select(i => texte.Substring(i * taille, Math.Min(taille, texte.Length - i * taille))));

    private static string Base32(ReadOnlySpan<byte> octets)
    {
        var sb = new StringBuilder((octets.Length * 8 + 4) / 5);
        int tampon = 0, bits = 0;
        foreach (var o in octets)
        {
            tampon = (tampon << 8) | o;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Alphabet[(tampon >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0) sb.Append(Alphabet[(tampon << (5 - bits)) & 31]);
        return sb.ToString();
    }

    private static byte[]? DeBase32(string texte)
    {
        var octets = new List<byte>(texte.Length * 5 / 8);
        int tampon = 0, bits = 0;
        foreach (var c in texte)
        {
            var v = Alphabet.IndexOf(c);
            if (v < 0) return null;
            tampon = (tampon << 5) | v;
            bits += 5;
            if (bits >= 8)
            {
                octets.Add((byte)(tampon >> (bits - 8)));
                bits -= 8;
            }
        }
        return octets.ToArray();
    }
}
