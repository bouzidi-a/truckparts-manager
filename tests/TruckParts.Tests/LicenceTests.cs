using System.Security.Cryptography;
using TruckParts.Domain;

namespace TruckParts.Tests;

public class LicenceTests
{
    private static (ECDsa Secrete, string Publique) PaireDeTest()
    {
        var secrete = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (secrete, Convert.ToBase64String(secrete.ExportSubjectPublicKeyInfo()));
    }

    [Fact]
    public void Code_du_poste_stable_en_4_groupes_et_different_d_un_PC_a_l_autre()
    {
        var code = Licence.CodePoste("3f2a9c1e-0b7d-4c55-9e21-5a6b7c8d9e0f");
        Assert.Matches("^[0-9A-Z]{4}-[0-9A-Z]{4}-[0-9A-Z]{4}-[0-9A-Z]{4}$", code);
        Assert.Equal(code, Licence.CodePoste("3F2A9C1E-0B7D-4C55-9E21-5A6B7C8D9E0F "));
        Assert.NotEqual(code, Licence.CodePoste("3f2a9c1e-0b7d-4c55-9e21-5a6b7c8d9e10"));
    }

    [Fact]
    public void Cle_valable_pour_son_PC_seulement()
    {
        var (secrete, publique) = PaireDeTest();
        var code = Licence.CodePoste("PC-du-magasin");
        var cle = Licence.Signer(code, secrete);

        Assert.True(Licence.Verifier(code, cle, publique));
        Assert.False(Licence.Verifier(Licence.CodePoste("autre-PC"), cle, publique));
    }

    [Fact]
    public void Cle_acceptee_sans_tirets_en_minuscules_ou_coupee_en_lignes()
    {
        var (secrete, publique) = PaireDeTest();
        var code = Licence.CodePoste("PC-du-magasin");
        var cle = Licence.Signer(code, secrete);

        Assert.True(Licence.Verifier(code, cle.Replace("-", "").ToLowerInvariant(), publique));
        Assert.True(Licence.Verifier(code.Replace("-", " "), cle.Insert(40, "\r\n  "), publique));
    }

    [Fact]
    public void Cle_modifiee_incomplete_ou_d_un_autre_vendeur_refusee()
    {
        var (secrete, publique) = PaireDeTest();
        var code = Licence.CodePoste("PC-du-magasin");
        var cle = Licence.Signer(code, secrete);
        var change = (cle[0] == 'A' ? 'B' : 'A') + cle[1..];

        Assert.False(Licence.Verifier(code, change, publique));
        Assert.False(Licence.Verifier(code, cle[..^6], publique));
        Assert.False(Licence.Verifier(code, "", publique));
        Assert.False(Licence.Verifier(code, null, publique));
        Assert.False(Licence.Verifier(code, Licence.Signer(code, PaireDeTest().Secrete), publique));
        // Clé faite avec une autre clé secrète que celle du vendeur : refusée par le programme.
        Assert.False(Licence.Verifier(code, cle));
    }

    [Fact]
    public void Cle_publique_du_programme_lisible()
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(Licence.ClePublique), out _);
        Assert.Equal(256, ecdsa.KeySize);
    }
}
