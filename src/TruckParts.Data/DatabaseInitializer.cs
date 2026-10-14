using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;

namespace TruckParts.Data;

/// <summary>Crée ou met à jour la base (migrations) et ajoute les rôles livrés avec l'application.</summary>
public static class DatabaseInitializer
{
    private static readonly (string Code, string Nom)[] RolesSysteme =
    [
        (RoleCodes.Admin, "Administrateur"),
        (RoleCodes.Gerant, "Gérant"),
        (RoleCodes.Vendeur, "Vendeur comptoir"),
        (RoleCodes.Magasinier, "Magasinier"),
    ];

    public static void Initialiser(TruckPartsDbContext db)
    {
        db.Database.Migrate();

        foreach (var (code, nom) in RolesSysteme)
        {
            var role = db.Roles.Include(r => r.Permissions).SingleOrDefault(r => r.Code == code);
            if (role is null)
            {
                role = new Role { Code = code, Nom = nom, Systeme = true };
                role.Permissions.AddRange(Permissions.ParDefaut(code).Select(p => new RolePermission { Permission = p }));
                db.Roles.Add(role);
            }
            else if (code == RoleCodes.Admin)
            {
                // L'administrateur reçoit aussi les droits ajoutés par une nouvelle version.
                var manquantes = Permissions.Toutes.Select(p => p.Code)
                    .Except(role.Permissions.Select(p => p.Permission));
                role.Permissions.AddRange(manquantes.Select(p => new RolePermission { Permission = p }));
            }
        }

        db.SaveChanges();
    }
}
