namespace TruckParts.Domain.Entities;

public class Role
{
    public int Id { get; set; }

    /// <summary>Code stable (voir <see cref="RoleCodes"/>).</summary>
    public string Code { get; set; } = "";

    public string Nom { get; set; } = "";

    /// <summary>Rôle livré avec l'application : ne peut pas être supprimé.</summary>
    public bool Systeme { get; set; }

    public List<RolePermission> Permissions { get; set; } = [];
}

public class RolePermission
{
    public int RoleId { get; set; }
    public string Permission { get; set; } = "";
}

public static class RoleCodes
{
    public const string Admin = "ADMIN";
    public const string Gerant = "GERANT";
    public const string Vendeur = "VENDEUR";
    public const string Magasinier = "MAGASINIER";
}
