using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Tests;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hacheur = new(iterations: 1_000);

    [Fact]
    public void Le_bon_mot_de_passe_est_accepte_et_un_mauvais_refuse()
    {
        var empreinte = _hacheur.Hacher("piece-renault-74");
        Assert.True(_hacheur.Verifier("piece-renault-74", empreinte));
        Assert.False(_hacheur.Verifier("piece-renault-75", empreinte));
    }

    [Fact]
    public void Deux_empreintes_du_meme_mot_de_passe_sont_differentes_grace_au_sel()
    {
        Assert.NotEqual(_hacheur.Hacher("identique"), _hacheur.Hacher("identique"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("texte-quelconque")]
    [InlineData("PBKDF2-SHA256$abc$xx$yy")]
    [InlineData("PBKDF2-SHA256$1000$pas-du-base64$pas-du-base64")]
    public void Une_empreinte_mal_formee_est_refusee_sans_planter(string stocke)
    {
        Assert.False(_hacheur.Verifier("nimporte", stocke));
    }

    [Fact]
    public void Le_mot_de_passe_n_est_jamais_stocke_en_clair()
    {
        Assert.DoesNotContain("secret-123", _hacheur.Hacher("secret-123"));
    }
}

public class InitialisationTests
{
    [Fact]
    public void Les_quatre_roles_sont_crees_et_l_administrateur_a_tous_les_droits()
    {
        using var t = new BaseDeTest();
        using var db = t.Db();
        var roles = db.Roles.Include(r => r.Permissions).ToList();

        Assert.Equal(
            new[] { RoleCodes.Admin, RoleCodes.Gerant, RoleCodes.Vendeur, RoleCodes.Magasinier }.Order(),
            roles.Select(r => r.Code).Order());
        var admin = roles.Single(r => r.Code == RoleCodes.Admin);
        Assert.Equal(Permissions.Toutes.Count, admin.Permissions.Count);
        // Le vendeur vend et crée des clients au comptoir, sans toucher aux conditions de vente.
        Assert.Equal([Permissions.TiersGerer, Permissions.VentesVendre],
            roles.Single(r => r.Code == RoleCodes.Vendeur).Permissions.Select(p => p.Permission).Order());
    }

    [Fact]
    public void L_initialisation_peut_etre_relancee_sans_doublons()
    {
        using var t = new BaseDeTest();
        using (var db = t.Db()) DatabaseInitializer.Initialiser(db);
        using var verif = t.Db();
        Assert.Equal(4, verif.Roles.Count());
        Assert.Equal(Permissions.Toutes.Count, verif.RolePermissions.Count(p => p.RoleId == verif.Roles.Single(r => r.Code == RoleCodes.Admin).Id));
    }
}

public class AuthServiceTests
{
    [Fact]
    public async Task Premier_demarrage_cree_un_administrateur_une_seule_fois()
    {
        using var t = new BaseDeTest();
        Assert.False(await t.Auth.ExisteUtilisateurAsync());

        await t.ConnecterAdminAsync();
        Assert.True(t.Session.EstAdministrateur);
        Assert.True(await t.Auth.ExisteUtilisateurAsync());

        var second = await t.Auth.CreerPremierAdministrateurAsync("autre", "Autre", "autre-mdp-1");
        Assert.False(second.Ok);
    }

    [Fact]
    public async Task Connexion_reussie_ouvre_la_session_quelle_que_soit_la_casse_du_nom()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await t.Auth.DeconnecterAsync();
        Assert.False(t.Session.EstConnecte);

        var resultat = await t.Auth.ConnecterAsync("  ADMIN ", BaseDeTest.MotDePasseAdmin);

        Assert.True(resultat.Ok);
        Assert.Equal("admin", t.Session.NomUtilisateur);
        Assert.True(t.Session.Peut(Permissions.UtilisateursGerer));
    }

    [Fact]
    public async Task Mauvais_mot_de_passe_est_refuse_et_trace_dans_le_journal()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await t.Auth.DeconnecterAsync();

        var resultat = await t.Auth.ConnecterAsync("admin", "faux");

        Assert.False(resultat.Ok);
        Assert.False(t.Session.EstConnecte);
        var journal = await t.Audit.RechercherAsync();
        Assert.Contains(journal, j => j.Action == AuditActions.EchecConnexion && j.NomUtilisateur == "admin");
    }

    [Fact]
    public async Task Cinq_echecs_bloquent_le_compte_deux_minutes()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await t.Auth.DeconnecterAsync();

        for (var i = 0; i < AuthService.EssaisAvantBlocage; i++)
            await t.Auth.ConnecterAsync("admin", "faux");

        var bloque = await t.Auth.ConnecterAsync("admin", BaseDeTest.MotDePasseAdmin);
        Assert.False(bloque.Ok);
        Assert.Contains("Trop d'essais", bloque.Erreur);

        t.Horloge.Avancer(AuthService.DureeBlocage + TimeSpan.FromSeconds(1));
        Assert.True((await t.Auth.ConnecterAsync("admin", BaseDeTest.MotDePasseAdmin)).Ok);
    }

    [Fact]
    public async Task Un_compte_desactive_ne_peut_pas_se_connecter()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var vendeur = await CreerVendeurAsync(t, "karim");
        Assert.True((await t.Utilisateurs.ModifierAsync(vendeur.Id, vendeur.NomComplet, vendeur.RoleId, actif: false)).Ok);
        await t.Auth.DeconnecterAsync();

        var resultat = await t.Auth.ConnecterAsync("karim", "vendeur-123");

        Assert.False(resultat.Ok);
        Assert.Contains("désactivé", resultat.Erreur);
    }

    [Fact]
    public async Task Nouvel_utilisateur_doit_changer_son_mot_de_passe_a_la_premiere_connexion()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await CreerVendeurAsync(t, "karim");
        await t.Auth.DeconnecterAsync();

        var connexion = await t.Auth.ConnecterAsync("karim", "vendeur-123");
        Assert.True(connexion.Ok);
        Assert.True(connexion.DoitChangerMotDePasse);

        Assert.False((await t.Auth.ChangerMotDePasseAsync("mauvais-ancien", "nouveau-456")).Ok);
        Assert.True((await t.Auth.ChangerMotDePasseAsync("vendeur-123", "nouveau-456")).Ok);

        await t.Auth.DeconnecterAsync();
        var ensuite = await t.Auth.ConnecterAsync("karim", "nouveau-456");
        Assert.True(ensuite.Ok);
        Assert.False(ensuite.DoitChangerMotDePasse);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("karim")]
    public async Task Mots_de_passe_trop_faibles_refuses(string motDePasse)
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var vendeur = (await t.Utilisateurs.ListerRolesAsync()).Single(r => r.Code == RoleCodes.Vendeur);

        var resultat = await t.Utilisateurs.CreerAsync("karim", "Karim", vendeur.Id, motDePasse);

        Assert.False(resultat.Ok);
    }

    internal static async Task<UtilisateurResume> CreerVendeurAsync(BaseDeTest t, string login)
    {
        var vendeur = (await t.Utilisateurs.ListerRolesAsync()).Single(r => r.Code == RoleCodes.Vendeur);
        var resultat = await t.Utilisateurs.CreerAsync(login, $"Vendeur {login}", vendeur.Id, "vendeur-123");
        Assert.True(resultat.Ok, resultat.Erreur);
        return (await t.Utilisateurs.ListerAsync()).Single(u => u.NomUtilisateur == login);
    }
}

public class UtilisateurServiceTests
{
    [Fact]
    public async Task Le_nom_d_utilisateur_est_unique_sans_tenir_compte_des_majuscules()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await AuthServiceTests.CreerVendeurAsync(t, "karim");
        var role = (await t.Utilisateurs.ListerRolesAsync()).Single(r => r.Code == RoleCodes.Vendeur);

        var doublon = await t.Utilisateurs.CreerAsync("KARIM", "Autre Karim", role.Id, "vendeur-999");

        Assert.False(doublon.Ok);
    }

    [Fact]
    public async Task Un_vendeur_ne_peut_pas_gerer_les_utilisateurs()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        await AuthServiceTests.CreerVendeurAsync(t, "karim");
        await t.Auth.DeconnecterAsync();
        await t.Auth.ConnecterAsync("karim", "vendeur-123");

        var role = (await t.Utilisateurs.ListerRolesAsync()).Single(r => r.Code == RoleCodes.Vendeur);
        var resultat = await t.Utilisateurs.CreerAsync("intrus", "Intrus", role.Id, "intrus-123");

        Assert.False(resultat.Ok);
    }

    [Fact]
    public async Task Il_reste_toujours_au_moins_un_administrateur_actif()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var roles = await t.Utilisateurs.ListerRolesAsync();
        var admin = (await t.Utilisateurs.ListerAsync()).Single();

        Assert.False((await t.Utilisateurs.ModifierAsync(admin.Id, admin.NomComplet, admin.RoleId, actif: false)).Ok);
        var gerant = roles.Single(r => r.Code == RoleCodes.Gerant);
        Assert.False((await t.Utilisateurs.ModifierAsync(admin.Id, admin.NomComplet, gerant.Id, actif: true)).Ok);
    }

    [Fact]
    public async Task Reinitialiser_un_mot_de_passe_oblige_a_le_changer()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var vendeur = await AuthServiceTests.CreerVendeurAsync(t, "karim");

        Assert.True((await t.Utilisateurs.ReinitialiserMotDePasseAsync(vendeur.Id, "provisoire-1")).Ok);
        await t.Auth.DeconnecterAsync();

        var connexion = await t.Auth.ConnecterAsync("karim", "provisoire-1");
        Assert.True(connexion.Ok);
        Assert.True(connexion.DoitChangerMotDePasse);
    }

    [Fact]
    public async Task Les_droits_d_un_role_se_modifient_mais_pas_ceux_de_l_administrateur()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var roles = await t.Utilisateurs.ListerRolesAsync();
        var vendeur = roles.Single(r => r.Code == RoleCodes.Vendeur);
        var admin = roles.Single(r => r.Code == RoleCodes.Admin);

        Assert.True((await t.Utilisateurs.ModifierPermissionsRoleAsync(vendeur.Id, [Permissions.PrixAchatVoir, "droit.inconnu"])).Ok);
        Assert.False((await t.Utilisateurs.ModifierPermissionsRoleAsync(admin.Id, [])).Ok);

        var apres = (await t.Utilisateurs.ListerRolesAsync()).Single(r => r.Code == RoleCodes.Vendeur);
        Assert.Equal([Permissions.PrixAchatVoir], apres.Permissions);
    }
}
