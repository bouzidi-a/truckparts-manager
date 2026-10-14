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
        _permissions = utilisateur.Role.Permissions.Select(p => p.Permission).ToHashSet();
        Changee?.Invoke(this, EventArgs.Empty);
    }

    public void Fermer()
    {
        UtilisateurId = null;
        NomUtilisateur = NomComplet = RoleCode = RoleNom = "";
        _permissions = [];
        Changee?.Invoke(this, EventArgs.Empty);
    }
}
