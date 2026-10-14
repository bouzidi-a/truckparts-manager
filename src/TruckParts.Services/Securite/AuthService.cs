using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;

namespace TruckParts.Services.Securite;

public sealed record ResultatConnexion(bool Ok, string? Erreur, bool DoitChangerMotDePasse = false);

/// <summary>Connexion, premier administrateur, changement de mot de passe.</summary>
public sealed class AuthService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    PasswordHasher hacheur,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    public const int EssaisAvantBlocage = 5;
    public static readonly TimeSpan DureeBlocage = TimeSpan.FromMinutes(2);

    private readonly ConcurrentDictionary<string, (int Echecs, DateTimeOffset? BloqueJusqua)> _tentatives = new();

    public static string Normaliser(string nomUtilisateur) => nomUtilisateur.Trim().ToLowerInvariant();

    public async Task<bool> ExisteUtilisateurAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await db.Utilisateurs.AnyAsync();
    }

    /// <summary>Premier démarrage : crée le compte administrateur, puis ouvre la session.</summary>
    public async Task<Resultat> CreerPremierAdministrateurAsync(string nomUtilisateur, string nomComplet, string motDePasse)
    {
        var login = Normaliser(nomUtilisateur);
        if (login.Length < 3) return Resultat.Echec("Le nom d'utilisateur doit contenir au moins 3 caractères.");
        if (string.IsNullOrWhiteSpace(nomComplet)) return Resultat.Echec("Indiquez le nom complet.");
        if (ReglesMotDePasse.Verifier(motDePasse, login) is { } erreur) return Resultat.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        if (await db.Utilisateurs.AnyAsync())
            return Resultat.Echec("Un administrateur existe déjà.");

        var roleAdmin = await db.Roles.Include(r => r.Permissions).SingleAsync(r => r.Code == RoleCodes.Admin);
        var utilisateur = new Utilisateur
        {
            NomUtilisateur = login,
            NomComplet = nomComplet.Trim(),
            MotDePasseHash = hacheur.Hacher(motDePasse),
            Role = roleAdmin,
            Actif = true,
            CreeLeUtc = horloge.GetUtcNow().UtcDateTime,
            DerniereConnexionUtc = horloge.GetUtcNow().UtcDateTime,
        };
        db.Utilisateurs.Add(utilisateur);
        await db.SaveChangesAsync();

        session.Ouvrir(utilisateur);
        await audit.EnregistrerAsync(AuditActions.PremierAdministrateur, "Utilisateur", utilisateur.Id.ToString());
        return Resultat.Succes;
    }

    public async Task<ResultatConnexion> ConnecterAsync(string nomUtilisateur, string motDePasse)
    {
        var login = Normaliser(nomUtilisateur);
        var maintenant = horloge.GetUtcNow();

        if (_tentatives.TryGetValue(login, out var etat) && etat.BloqueJusqua > maintenant)
        {
            var minutes = Math.Ceiling((etat.BloqueJusqua.Value - maintenant).TotalMinutes);
            return new(false, $"Trop d'essais. Réessayez dans {minutes} minute(s).");
        }

        await using var db = await fabrique.CreateDbContextAsync();
        var utilisateur = await db.Utilisateurs
            .Include(u => u.Role).ThenInclude(r => r.Permissions)
            .SingleOrDefaultAsync(u => u.NomUtilisateur == login);

        if (utilisateur is null || !hacheur.Verifier(motDePasse, utilisateur.MotDePasseHash))
        {
            var echecs = (etat.Echecs) + 1;
            _tentatives[login] = echecs >= EssaisAvantBlocage ? (0, maintenant + DureeBlocage) : (echecs, null);
            await audit.EnregistrerAsync(AuditActions.EchecConnexion, "Utilisateur", null, null, login);
            return new(false, "Nom d'utilisateur ou mot de passe incorrect.");
        }

        if (!utilisateur.Actif)
        {
            await audit.EnregistrerAsync(AuditActions.EchecConnexion, "Utilisateur", utilisateur.Id.ToString(), "Compte désactivé", login);
            return new(false, "Ce compte est désactivé. Adressez-vous à l'administrateur.");
        }

        _tentatives.TryRemove(login, out _);
        utilisateur.DerniereConnexionUtc = maintenant.UtcDateTime;
        await db.SaveChangesAsync();

        session.Ouvrir(utilisateur);
        await audit.EnregistrerAsync(AuditActions.Connexion, "Utilisateur", utilisateur.Id.ToString());
        return new(true, null, utilisateur.DoitChangerMotDePasse);
    }

    public async Task<Resultat> ChangerMotDePasseAsync(string ancien, string nouveau)
    {
        if (!session.EstConnecte) return Resultat.Echec("Aucun utilisateur connecté.");
        if (ReglesMotDePasse.Verifier(nouveau, session.NomUtilisateur) is { } erreur) return Resultat.Echec(erreur);
        if (ancien == nouveau) return Resultat.Echec("Le nouveau mot de passe doit être différent de l'ancien.");

        await using var db = await fabrique.CreateDbContextAsync();
        var utilisateur = await db.Utilisateurs.SingleAsync(u => u.Id == session.UtilisateurId);
        if (!hacheur.Verifier(ancien, utilisateur.MotDePasseHash))
            return Resultat.Echec("L'ancien mot de passe est incorrect.");

        utilisateur.MotDePasseHash = hacheur.Hacher(nouveau);
        utilisateur.DoitChangerMotDePasse = false;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.MotDePasseChange, "Utilisateur", utilisateur.Id.ToString());
        return Resultat.Succes;
    }

    public async Task DeconnecterAsync()
    {
        if (!session.EstConnecte) return;
        await audit.EnregistrerAsync(AuditActions.Deconnexion, "Utilisateur", session.UtilisateurId.ToString());
        session.Fermer();
    }
}
