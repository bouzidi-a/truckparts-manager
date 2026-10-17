namespace TruckParts.Domain.Entities;

/// <summary>Personne qui se connecte à l'application (vendeur, magasinier, gérant…).</summary>
public class Utilisateur
{
    public int Id { get; set; }

    /// <summary>Identifiant de connexion, toujours stocké en minuscules.</summary>
    public string NomUtilisateur { get; set; } = "";

    public string NomComplet { get; set; } = "";

    /// <summary>Empreinte PBKDF2 du mot de passe (jamais le mot de passe lui-même).</summary>
    public string MotDePasseHash { get; set; } = "";

    public bool Actif { get; set; } = true;

    /// <summary>Vrai après création ou réinitialisation : l'utilisateur choisit son mot de passe à la connexion.</summary>
    public bool DoitChangerMotDePasse { get; set; }

    /// <summary>Langue de l'interface : « fr » ou « ar » (arabe, de droite à gauche).</summary>
    public string Langue { get; set; } = "fr";

    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;

    public DateTime CreeLeUtc { get; set; }
    public DateTime? DerniereConnexionUtc { get; set; }
}
