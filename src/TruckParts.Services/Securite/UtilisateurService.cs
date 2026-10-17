using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;

namespace TruckParts.Services.Securite;

public sealed record UtilisateurResume(
    int Id, string NomUtilisateur, string NomComplet, int RoleId, string RoleNom, bool Actif,
    bool DoitChangerMotDePasse, DateTime? DerniereConnexionUtc);

public sealed record RoleResume(int Id, string Code, string Nom, bool Systeme, IReadOnlyList<string> Permissions)
{
    public bool EstAdministrateur => Code == RoleCodes.Admin;
}

/// <summary>Gestion des comptes utilisateurs et des droits des rôles (réservé au droit « utilisateurs.gerer »).</summary>
public sealed class UtilisateurService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    PasswordHasher hacheur,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de gérer les utilisateurs.";

    public async Task<IReadOnlyList<UtilisateurResume>> ListerAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await db.Utilisateurs.AsNoTracking()
            .OrderBy(u => u.NomComplet)
            .Select(u => new UtilisateurResume(u.Id, u.NomUtilisateur, u.NomComplet, u.RoleId, u.Role.Nom,
                u.Actif, u.DoitChangerMotDePasse, u.DerniereConnexionUtc))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<RoleResume>> ListerRolesAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var roles = await db.Roles.AsNoTracking().Include(r => r.Permissions).OrderBy(r => r.Id).ToListAsync();
        return roles.Select(r => new RoleResume(r.Id, r.Code, r.Nom, r.Systeme,
            r.Code == RoleCodes.Admin
                ? Permissions.Toutes.Select(p => p.Code).ToList()
                : r.Permissions.Select(p => p.Permission).ToList())).ToList();
    }

    public async Task<Resultat> CreerAsync(string nomUtilisateur, string nomComplet, int roleId, string motDePasseInitial)
    {
        if (!session.Peut(Permissions.UtilisateursGerer)) return Resultat.Echec(Refus);

        var login = AuthService.Normaliser(nomUtilisateur);
        if (login.Length < 3) return Resultat.Echec("Le nom d'utilisateur doit contenir au moins 3 caractères.");
        if (login.Any(char.IsWhiteSpace)) return Resultat.Echec("Le nom d'utilisateur ne doit pas contenir d'espace.");
        if (string.IsNullOrWhiteSpace(nomComplet)) return Resultat.Echec("Indiquez le nom complet.");
        if (ReglesMotDePasse.Verifier(motDePasseInitial, login) is { } erreur) return Resultat.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        if (await db.Utilisateurs.AnyAsync(u => u.NomUtilisateur == login))
            return Resultat.Echec($"Le nom d'utilisateur « {login} » existe déjà.");
        if (!await db.Roles.AnyAsync(r => r.Id == roleId))
            return Resultat.Echec("Choisissez un rôle.");

        var utilisateur = new Utilisateur
        {
            NomUtilisateur = login,
            NomComplet = nomComplet.Trim(),
            RoleId = roleId,
            MotDePasseHash = hacheur.Hacher(motDePasseInitial),
            DoitChangerMotDePasse = true,
            Actif = true,
            CreeLeUtc = horloge.GetUtcNow().UtcDateTime,
        };
        db.Utilisateurs.Add(utilisateur);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.UtilisateurCree, "Utilisateur", utilisateur.Id.ToString(), login);
        return Resultat.Succes;
    }

    public async Task<Resultat> ModifierAsync(int id, string nomComplet, int roleId, bool actif)
    {
        if (!session.Peut(Permissions.UtilisateursGerer)) return Resultat.Echec(Refus);
        if (string.IsNullOrWhiteSpace(nomComplet)) return Resultat.Echec("Indiquez le nom complet.");

        await using var db = await fabrique.CreateDbContextAsync();
        var utilisateur = await db.Utilisateurs.Include(u => u.Role).SingleOrDefaultAsync(u => u.Id == id);
        if (utilisateur is null) return Resultat.Echec("Utilisateur introuvable.");
        var nouveauRole = await db.Roles.SingleOrDefaultAsync(r => r.Id == roleId);
        if (nouveauRole is null) return Resultat.Echec("Choisissez un rôle.");

        if (id == session.UtilisateurId && !actif)
            return Resultat.Echec("Vous ne pouvez pas désactiver votre propre compte.");

        var perdAdmin = utilisateur.Role.Code == RoleCodes.Admin && utilisateur.Actif
            && (!actif || nouveauRole.Code != RoleCodes.Admin);
        if (perdAdmin)
        {
            var autresAdmins = await db.Utilisateurs.CountAsync(u =>
                u.Id != id && u.Actif && u.Role.Code == RoleCodes.Admin);
            if (autresAdmins == 0)
                return Resultat.Echec("Il doit toujours rester au moins un administrateur actif.");
        }

        var changements = new List<string>();
        if (utilisateur.NomComplet != nomComplet.Trim()) changements.Add("nom");
        if (utilisateur.RoleId != roleId) changements.Add($"rôle → {nouveauRole.Nom}");
        if (utilisateur.Actif != actif) changements.Add(actif ? "réactivé" : "désactivé");

        utilisateur.NomComplet = nomComplet.Trim();
        utilisateur.RoleId = roleId;
        utilisateur.Actif = actif;
        await db.SaveChangesAsync();

        if (changements.Count > 0)
            await audit.EnregistrerAsync(AuditActions.UtilisateurModifie, "Utilisateur", id.ToString(),
                $"{utilisateur.NomUtilisateur} : {string.Join(", ", changements)}");
        return Resultat.Succes;
    }

    /// <summary>Langue de l'interface de l'utilisateur connecté (pas de droit particulier : c'est sa préférence).</summary>
    public async Task<Resultat> DefinirMaLangueAsync(string langue)
    {
        if (session.UtilisateurId is not { } id) return Resultat.Echec("Connectez-vous d'abord.");
        if (langue is not ("fr" or "ar")) return Resultat.Echec("Langue inconnue.");
        await using var db = await fabrique.CreateDbContextAsync();
        var u = await db.Utilisateurs.SingleAsync(x => x.Id == id);
        u.Langue = langue;
        await db.SaveChangesAsync();
        session.DefinirLangue(langue);
        return Resultat.Succes;
    }

    public async Task<Resultat> ReinitialiserMotDePasseAsync(int id, string nouveauMotDePasse)
    {
        if (!session.Peut(Permissions.UtilisateursGerer)) return Resultat.Echec(Refus);

        await using var db = await fabrique.CreateDbContextAsync();
        var utilisateur = await db.Utilisateurs.SingleOrDefaultAsync(u => u.Id == id);
        if (utilisateur is null) return Resultat.Echec("Utilisateur introuvable.");
        if (ReglesMotDePasse.Verifier(nouveauMotDePasse, utilisateur.NomUtilisateur) is { } erreur)
            return Resultat.Echec(erreur);

        utilisateur.MotDePasseHash = hacheur.Hacher(nouveauMotDePasse);
        utilisateur.DoitChangerMotDePasse = true;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.MotDePasseReinitialise, "Utilisateur", id.ToString(), utilisateur.NomUtilisateur);
        return Resultat.Succes;
    }

    public async Task<Resultat> ModifierPermissionsRoleAsync(int roleId, IEnumerable<string> permissions)
    {
        if (!session.Peut(Permissions.UtilisateursGerer)) return Resultat.Echec(Refus);

        await using var db = await fabrique.CreateDbContextAsync();
        var role = await db.Roles.Include(r => r.Permissions).SingleOrDefaultAsync(r => r.Id == roleId);
        if (role is null) return Resultat.Echec("Rôle introuvable.");
        if (role.Code == RoleCodes.Admin)
            return Resultat.Echec("L'administrateur a toujours tous les droits.");

        var connues = Permissions.Toutes.Select(p => p.Code).ToHashSet();
        var voulues = permissions.Where(connues.Contains).ToHashSet();
        var actuelles = role.Permissions.Select(p => p.Permission).ToHashSet();

        role.Permissions.RemoveAll(p => !voulues.Contains(p.Permission));
        role.Permissions.AddRange(voulues.Except(actuelles).Select(p => new RolePermission { Permission = p }));
        await db.SaveChangesAsync();

        var ajoutees = voulues.Except(actuelles).ToList();
        var retirees = actuelles.Except(voulues).ToList();
        if (ajoutees.Count + retirees.Count > 0)
            await audit.EnregistrerAsync(AuditActions.RoleModifie, "Role", role.Code,
                $"{role.Nom} : +[{string.Join(", ", ajoutees)}] −[{string.Join(", ", retirees)}]");
        return Resultat.Succes;
    }
}
