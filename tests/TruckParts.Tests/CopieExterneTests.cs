using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services;

namespace TruckParts.Tests;

public class ChiffrementSauvegardeTests
{
    private static byte[] Chiffrer(byte[] clair, string phrase)
    {
        using var cible = new MemoryStream();
        ChiffrementSauvegarde.Chiffrer(new MemoryStream(clair), cible, phrase, iterations: 10_000);
        return cible.ToArray();
    }

    private static byte[] Dechiffrer(byte[] chiffre, string phrase)
    {
        using var cible = new MemoryStream();
        ChiffrementSauvegarde.Dechiffrer(new MemoryStream(chiffre), cible, phrase);
        return cible.ToArray();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(1 << 20)]          // exactement un morceau
    [InlineData((5 << 20) / 2)]    // deux morceaux et demi
    public void Aller_retour_exact(int taille)
    {
        var clair = RandomNumberGenerator.GetBytes(taille);
        var chiffre = Chiffrer(clair, "camion rouge 2026");
        Assert.Equal(clair, Dechiffrer(chiffre, "camion rouge 2026"));
        if (taille > 64) Assert.False(chiffre.AsSpan().IndexOf(clair.AsSpan(0, 64)) >= 0); // rien en clair
    }

    [Fact]
    public void Mauvaise_phrase_octet_change_copie_coupee_ou_autre_fichier_refuses()
    {
        var clair = RandomNumberGenerator.GetBytes((3 << 20) / 2);
        var chiffre = Chiffrer(clair, "camion rouge 2026");

        Assert.ThrowsAny<CryptographicException>(() => Dechiffrer(chiffre, "camion bleu 2026"));

        var change = (byte[])chiffre.Clone();
        change[^100] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => Dechiffrer(change, "camion rouge 2026"));

        // Le dernier morceau enlevé : le premier n'était pas marqué « dernier », la copie est refusée.
        var coupe = chiffre.AsSpan(0, 44 + 4 + (1 << 20) + 16).ToArray();
        Assert.ThrowsAny<CryptographicException>(() => Dechiffrer(coupe, "camion rouge 2026"));

        Assert.Throws<InvalidDataException>(() => Dechiffrer("SQLite format 3\0 pas une copie"u8.ToArray(), "camion rouge 2026"));
    }
}

public class CopieExterneTests
{
    private const string Phrase = "camion rouge 2026";

    [Fact]
    public async Task Chaque_sauvegarde_est_copiee_chiffree_et_se_restaure_avec_la_phrase()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var usb = Path.Combine(t.Dossier, "cle-usb", CopieExterneService.SousDossier);
        Directory.CreateDirectory(Path.GetDirectoryName(usb)!);

        Assert.False((await t.CopieExterne.ConfigurerAsync(true, usb, 30, "court")).Ok);
        Assert.False((await t.CopieExterne.ConfigurerAsync(true, usb, 30, null)).Ok);                       // pas encore de phrase
        Assert.False((await t.CopieExterne.ConfigurerAsync(true, Path.Combine(t.Dossier, "absent", "x"), 30, Phrase)).Ok);
        Assert.False((await t.CopieExterne.ConfigurerAsync(true, t.Chemins.DossierDonnees, 30, Phrase)).Ok); // pas sur ce PC
        Assert.True((await t.CopieExterne.ConfigurerAsync(true, usb, 30, Phrase)).Ok);
        Assert.True(t.CopieExterne.PhraseConnue);
        Assert.DoesNotContain(Phrase, await File.ReadAllTextAsync(t.Chemins.CheminCopieExterne));          // jamais en clair
        Assert.NotNull(t.CopieExterne.Alerte());                                                           // aucune copie encore

        var sauvegarde = await t.Sauvegardes.CreerAsync("test");
        var copie = Assert.Single(t.CopieExterne.Lister());
        Assert.Equal(Path.GetFileNameWithoutExtension(sauvegarde) + ".tpsauv", copie.Nom);
        Assert.Null(t.CopieExterne.Alerte());
        Assert.Null(t.CopieExterne.Lire().DerniereErreur);

        Assert.False((await t.CopieExterne.DechiffrerAsync(copie.Chemin, "mauvaise phrase")).Ok);
        var dechiffre = await t.CopieExterne.DechiffrerAsync(copie.Chemin, Phrase);
        Assert.True(dechiffre.Ok, dechiffre.Erreur);
        Assert.Equal(await File.ReadAllBytesAsync(sauvegarde), await File.ReadAllBytesAsync(dechiffre.Valeur!));

        // Restauration depuis la copie : le fichier déchiffré suit le chemin habituel.
        await AuthServiceTests.CreerVendeurAsync(t, "karim");
        if (t.EstPostgres) Assert.True((await t.Sauvegardes.RestaurerSurServeurAsync(dechiffre.Valeur!)).Ok);
        else
        {
            Assert.True((await t.Sauvegardes.ProgrammerRestaurationAsync(dechiffre.Valeur!)).Ok);
            Assert.True(SauvegardeService.AppliquerRestaurationEnAttente(t.Chemins));
        }
        Assert.Single(await t.Utilisateurs.ListerAsync());
        File.Delete(dechiffre.Valeur!);
    }

    [Fact]
    public async Task Cle_debranchee_la_sauvegarde_locale_reste_et_une_alerte_le_dit()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var cle = Path.Combine(t.Dossier, "cle-usb");
        var usb = Path.Combine(cle, CopieExterneService.SousDossier);
        Directory.CreateDirectory(cle);
        Assert.True((await t.CopieExterne.ConfigurerAsync(true, usb, 2, Phrase)).Ok);
        for (var i = 0; i < 3; i++)
        {
            await t.Sauvegardes.CreerAsync("test");
            t.Horloge.Avancer(TimeSpan.FromMinutes(1));
        }
        Assert.Equal(2, t.CopieExterne.Lister().Count); // les plus anciennes copies sont retirées

        Directory.Delete(cle, recursive: true); // clé USB débranchée
        var locale = await t.Sauvegardes.CreerAsync("test");
        Assert.True(File.Exists(locale));
        Assert.Contains("a échoué", t.CopieExterne.Alerte());

        t.Horloge.Avancer(TimeSpan.FromDays(3));
        Directory.CreateDirectory(cle); // rebranchée
        await t.Sauvegardes.CreerAsync("test");
        Assert.Null(t.CopieExterne.Alerte());

        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.CopieExterne.ConfigurerAsync(false, null, 30, null)).Ok);
        Assert.False((await t.CopieExterne.DechiffrerAsync(t.CopieExterne.Lister()[0].Chemin, Phrase)).Ok);
    }
}
