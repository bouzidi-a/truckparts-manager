using TruckParts.Domain.Entities;

namespace TruckParts.Services.Securite;

/// <summary>L'utilisateur connecté sur ce poste et ses droits.</summary>
public sealed class SessionUtilisateur
{
    private HashSet<string> _permissions = [];

    public int? UtilisateurId { get; private set; }
    public string NomUtilisateur { get; private set; } = "";
    public string NomComplet { get; private set; } = "";
    public string RoleCode { get; private set; } = "";
    public string RoleNom { get; private set; } = "";
    public string Langue { get; private set; } = "fr";

    public bool EstConnecte => UtilisateurId is not null;
    public bool EstAdministrateur => RoleCode == RoleCodes.Admin;

    public event EventHandler? Changee;

    public bool Peut(string permission) => EstConnecte && (EstAdministrateur || _permissions.Contains(permission));

    public void Ouvrir(Utilisateur utilisateur)
    {
        UtilisateurId = utilisateur.Id;
        NomUtilisateur = utilisateur.NomUtilisateur;
        NomComplet = utilisateur.NomComplet;
        RoleCode = utilisateur.Role.Code;
        RoleNom = utilisateur.Role.Nom;
        Langue = utilisateur.Langue;
        _permissions = utilisateur.Role.Permissions.Select(p => p.Permission).ToHashSet();
        Changee?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>La langue vient d'être changée pour l'utilisateur connecté.</summary>
    public void DefinirLangue(string langue) => Langue = langue;

    public void Fermer()
    {
        UtilisateurId = null;
        NomUtilisateur = NomComplet = RoleCode = RoleNom = "";
        Langue = "fr";
        _permissions = [];
        Changee?.Invoke(this, EventArgs.Empty);
    }
}
