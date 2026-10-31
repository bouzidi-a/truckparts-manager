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
    public void Code_du_poste_un_segment_par_element_et_different_d_un_PC_a_l_autre()
    {
        var code = Licence.CodePoste("windows-123", "carte-mère-AB", "disque-XY");
        Assert.Matches("^[0-9A-Z]{5}-[0-9A-Z]{5}-[0-9A-Z]{5}$", code);
        // Stable : mêmes éléments, mêmes espaces/casse → même code.
        Assert.Equal(code, Licence.CodePoste("WINDOWS-123 ", "carte-mère-ab", "DISQUE-XY"));
        // Un élément différent → le code change.
        Assert.NotEqual(code, Licence.CodePoste("windows-123", "carte-mère-AB", "autre-disque"));
    }

    [Fact]
    public void Segments_en_commun_compte_les_elements_identiques()
    {
        var a = Licence.CodePoste("W1", "M1", "D1");
        var tousPareils = Licence.CodePoste("W1", "M1", "D1");
        var disqueChange = Licence.CodePoste("W1", "M1", "D2");
        var carteEtDisque = Licence.CodePoste("W1", "M2", "D2");
        var autrePc = Licence.CodePoste("W9", "M9", "D9");

        Assert.Equal(3, Licence.SegmentsEnCommun(a, tousPareils));
        Assert.Equal(2, Licence.SegmentsEnCommun(a, disqueChange)); // un seul élément changé → la clé reste bonne
        Assert.Equal(1, Licence.SegmentsEnCommun(a, carteEtDisque)); // deux changés → une nouvelle clé est nécessaire
        Assert.Equal(0, Licence.SegmentsEnCommun(a, autrePc)); // copie sur un autre PC : rien ne correspond
        Assert.Equal(3, Licence.SegmentsEnCommun(a.Replace("-", "").ToLowerInvariant(), tousPareils));
    }

    [Fact]
    public void Deux_elements_sur_trois_suffisent_un_seul_non()
    {
        // Reproduit la règle d'activation : la clé signe le code d'origine, on tolère qu'un élément change (≥ 2 sur 3).
        var (secrete, publique) = PaireDeTest();
        var origine = Licence.CodePoste("W1", "M1", "D1");
        var cle = Licence.Signer(origine, secrete);

        bool Active(string codeActuel) => Licence.Verifier(origine, cle, publique) && Licence.SegmentsEnCommun(origine, codeActuel) >= 2;

        Assert.True(Active(Licence.CodePoste("W1", "M1", "D1")));   // rien n'a changé
        Assert.True(Active(Licence.CodePoste("W1", "M1", "D2")));   // disque remplacé
        Assert.False(Active(Licence.CodePoste("W1", "M2", "D2")));  // carte mère ET disque remplacés
        Assert.False(Active(Licence.CodePoste("W9", "M9", "D9")));  // autre PC (clé copiée)
    }

    [Fact]
    public void Cle_valable_pour_son_code_seulement()
    {
        var (secrete, publique) = PaireDeTest();
        var code = Licence.CodePoste("W1", "M1", "D1");
        var cle = Licence.Signer(code, secrete);

        Assert.True(Licence.Verifier(code, cle, publique));
        Assert.False(Licence.Verifier(Licence.CodePoste("W9", "M9", "D9"), cle, publique));
    }

    [Fact]
    public void Cle_acceptee_sans_tirets_en_minuscules_ou_coupee_en_lignes()
    {
        var (secrete, publique) = PaireDeTest();
        var code = Licence.CodePoste("W1", "M1", "D1");
        var cle = Licence.Signer(code, secrete);

        Assert.True(Licence.Verifier(code, cle.Replace("-", "").ToLowerInvariant(), publique));
        Assert.True(Licence.Verifier(code.Replace("-", " "), cle.Insert(40, "\r\n  "), publique));
    }

    [Fact]
    public void Cle_modifiee_incomplete_ou_d_un_autre_vendeur_refusee()
    {
        var (secrete, publique) = PaireDeTest();
        var code = Licence.CodePoste("W1", "M1", "D1");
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
    public void Cle_publique_du_programme_lisible_et_intacte()
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(Licence.ClePublique), out _);
        Assert.Equal(256, ecdsa.KeySize);

        // L'empreinte protège contre le remplacement de la clé publique par celle d'un pirate.
        Assert.True(Licence.ClePubliqueIntacte());
        Assert.False(Licence.ClePubliqueIntacte(PaireDeTest().Publique));
    }
}
