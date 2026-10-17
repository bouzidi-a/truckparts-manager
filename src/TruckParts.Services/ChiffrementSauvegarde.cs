using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace TruckParts.Services;

/// <summary>
/// Chiffrement des copies de sauvegarde hors du magasin (fichier .tpsauv). AES-256-GCM par morceaux de 1 Mo, clé tirée
/// de la phrase secrète par PBKDF2-SHA256 (sel aléatoire). Chaque morceau est authentifié avec l'en-tête, son rang et
/// « dernier morceau » : une mauvaise phrase, un octet changé, un morceau en moins ou un fichier coupé sont refusés.
/// Sans la phrase, la copie est illisible — y compris pour nous.
/// </summary>
public static class ChiffrementSauvegarde
{
    public const string Extension = ".tpsauv";
    private static readonly byte[] Signature = Encoding.ASCII.GetBytes("TPSAUV01");
    private const int TailleMorceau = 1 << 20;
    private const int IterationsParDefaut = 300_000;
    private const int TailleSel = 16;
    private const int TailleTag = 16;
    private const int TailleEnTete = 8 + 4 + TailleSel + 8 + 4; // signature, itérations, sel, préfixe du nonce, taille des morceaux

    public static void Chiffrer(Stream source, Stream cible, string phrase, int iterations = IterationsParDefaut)
    {
        var sel = RandomNumberGenerator.GetBytes(TailleSel);
        var prefixe = RandomNumberGenerator.GetBytes(8);
        var entete = new byte[TailleEnTete];
        Signature.CopyTo(entete, 0);
        BinaryPrimitives.WriteInt32LittleEndian(entete.AsSpan(8), iterations);
        sel.CopyTo(entete, 12);
        prefixe.CopyTo(entete, 12 + TailleSel);
        BinaryPrimitives.WriteInt32LittleEndian(entete.AsSpan(20 + TailleSel), TailleMorceau);
        cible.Write(entete);

        using var aes = new AesGcm(Cle(phrase, sel, iterations), TailleTag);
        var actuel = new byte[TailleMorceau];
        var suivant = new byte[TailleMorceau];
        var lus = Remplir(source, actuel);
        uint rang = 0;
        while (true)
        {
            var lusSuivant = lus == TailleMorceau ? Remplir(source, suivant) : 0;
            var dernier = lusSuivant == 0;
            var chiffre = new byte[lus];
            var tag = new byte[TailleTag];
            aes.Encrypt(Nonce(prefixe, rang), actuel.AsSpan(0, lus), chiffre, tag, DonneesAssociees(entete, rang, dernier));
            var longueur = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(longueur, lus);
            cible.Write(longueur);
            cible.Write(chiffre);
            cible.Write(tag);
            if (dernier) break;
            (actuel, suivant) = (suivant, actuel);
            lus = lusSuivant;
            rang++;
        }
    }

    /// <exception cref="CryptographicException">Mauvaise phrase secrète, ou fichier abîmé ou incomplet.</exception>
    /// <exception cref="InvalidDataException">Ce n'est pas une copie de sauvegarde TruckParts.</exception>
    public static void Dechiffrer(Stream source, Stream cible, string phrase)
    {
        var entete = new byte[TailleEnTete];
        if (Remplir(source, entete) != TailleEnTete || !entete.AsSpan(0, 8).SequenceEqual(Signature))
            throw new InvalidDataException("Ce fichier n'est pas une copie de sauvegarde TruckParts.");
        var iterations = BinaryPrimitives.ReadInt32LittleEndian(entete.AsSpan(8));
        var sel = entete.AsSpan(12, TailleSel).ToArray();
        var prefixe = entete.AsSpan(12 + TailleSel, 8).ToArray();
        var taille = BinaryPrimitives.ReadInt32LittleEndian(entete.AsSpan(20 + TailleSel));
        if (iterations is < 10_000 or > 10_000_000 || taille is < 1 or > 64 << 20)
            throw new InvalidDataException("En-tête de la copie illisible.");

        using var aes = new AesGcm(Cle(phrase, sel, iterations), TailleTag);
        var longueur = new byte[4];
        uint rang = 0;
        while (true)
        {
            if (Remplir(source, longueur) != 4) throw new CryptographicException("Copie incomplète.");
            var n = BinaryPrimitives.ReadInt32LittleEndian(longueur);
            if (n < 0 || n > taille) throw new CryptographicException("Copie abîmée.");
            var chiffre = new byte[n];
            var tag = new byte[TailleTag];
            if (Remplir(source, chiffre) != n || Remplir(source, tag) != TailleTag) throw new CryptographicException("Copie incomplète.");
            // Le dernier morceau est le seul plus court que la taille normale, ou celui après lequel le fichier s'arrête.
            var dernier = source.Position == source.Length;
            var clair = new byte[n];
            aes.Decrypt(Nonce(prefixe, rang), chiffre, tag, clair, DonneesAssociees(entete, rang, dernier));
            cible.Write(clair);
            if (dernier) return;
            rang++;
        }
    }

    private static byte[] Cle(string phrase, byte[] sel, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(phrase), sel, iterations, HashAlgorithmName.SHA256, 32);

    private static byte[] Nonce(byte[] prefixe, uint rang)
    {
        var nonce = new byte[12];
        prefixe.CopyTo(nonce, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(nonce.AsSpan(8), rang);
        return nonce;
    }

    private static byte[] DonneesAssociees(byte[] entete, uint rang, bool dernier)
    {
        var donnees = new byte[entete.Length + 5];
        entete.CopyTo(donnees, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(donnees.AsSpan(entete.Length), rang);
        donnees[^1] = dernier ? (byte)1 : (byte)0;
        return donnees;
    }

    private static int Remplir(Stream flux, byte[] tampon)
    {
        var total = 0;
        while (total < tampon.Length)
        {
            var n = flux.Read(tampon, total, tampon.Length - total);
            if (n == 0) break;
            total += n;
        }
        return total;
    }
}
