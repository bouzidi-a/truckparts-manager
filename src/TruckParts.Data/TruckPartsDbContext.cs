using Microsoft.EntityFrameworkCore;
using TruckParts.Domain.Entities;

namespace TruckParts.Data;

public class TruckPartsDbContext(DbContextOptions<TruckPartsDbContext> options) : DbContext(options)
{
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Parametre> Parametres => Set<Parametre>();
    public DbSet<JournalAudit> JournalAudit => Set<JournalAudit>();
    public DbSet<Compteur> Compteurs => Set<Compteur>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Utilisateur>(e =>
        {
            e.ToTable("Utilisateurs");
            e.Property(x => x.NomUtilisateur).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.NomUtilisateur).IsUnique();
            e.Property(x => x.NomComplet).HasMaxLength(100).IsRequired();
            e.Property(x => x.MotDePasseHash).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("Roles");
            e.Property(x => x.Code).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Nom).HasMaxLength(60).IsRequired();
            e.HasMany(x => x.Permissions).WithOne().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RolePermission>(e =>
        {
            e.ToTable("RolePermissions");
            e.HasKey(x => new { x.RoleId, x.Permission });
            e.Property(x => x.Permission).HasMaxLength(60);
        });

        modelBuilder.Entity<Parametre>(e =>
        {
            e.ToTable("Parametres");
            e.HasKey(x => x.Cle);
            e.Property(x => x.Cle).HasMaxLength(100);
        });

        modelBuilder.Entity<JournalAudit>(e =>
        {
            e.ToTable("JournalAudit");
            e.HasIndex(x => x.DateUtc);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.Property(x => x.Action).HasMaxLength(80).IsRequired();
            e.Property(x => x.Entite).HasMaxLength(60);
            e.Property(x => x.EntiteId).HasMaxLength(60);
            e.Property(x => x.Poste).HasMaxLength(60);
        });

        modelBuilder.Entity<Compteur>(e =>
        {
            e.ToTable("Compteurs");
            e.HasKey(x => new { x.TypeDocument, x.Annee });
            e.Property(x => x.TypeDocument).HasMaxLength(10);
        });
    }
}
