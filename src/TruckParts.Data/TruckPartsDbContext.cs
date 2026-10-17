using Microsoft.EntityFrameworkCore;
using TruckParts.Domain.Entities;

namespace TruckParts.Data;

/// <summary>
/// La base du magasin : un fichier SQLite sur un seul PC, ou PostgreSQL sur le PC serveur quand plusieurs postes
/// travaillent ensemble (docs/13). Le modèle est le même ; seules quelques conventions changent avec PostgreSQL.
/// </summary>
public class TruckPartsDbContext(DbContextOptions<TruckPartsDbContext> options) : DbContext(options)
{
    /// <summary>Vrai sur le serveur PostgreSQL (plusieurs postes).</summary>
    public bool EstPostgres => Database.IsNpgsql();

    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Parametre> Parametres => Set<Parametre>();
    public DbSet<JournalAudit> JournalAudit => Set<JournalAudit>();
    public DbSet<Compteur> Compteurs => Set<Compteur>();

    public DbSet<Famille> Familles => Set<Famille>();
    public DbSet<MarqueFabricant> MarquesFabricants => Set<MarqueFabricant>();
    public DbSet<MarqueVehicule> MarquesVehicules => Set<MarqueVehicule>();
    public DbSet<ModeleVehicule> ModelesVehicules => Set<ModeleVehicule>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<ArticleReference> ArticleReferences => Set<ArticleReference>();
    public DbSet<ArticleCompatibilite> ArticleCompatibilites => Set<ArticleCompatibilite>();
    public DbSet<KitComposant> KitComposants => Set<KitComposant>();
    public DbSet<Depot> Depots => Set<Depot>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Emplacement> Emplacements => Set<Emplacement>();
    public DbSet<ArticleEmplacement> ArticleEmplacements => Set<ArticleEmplacement>();
    public DbSet<MouvementStock> MouvementsStock => Set<MouvementStock>();

    public DbSet<Client> Clients => Set<Client>();
    public DbSet<VehiculeClient> VehiculesClients => Set<VehiculeClient>();
    public DbSet<ClientFavori> ClientFavoris => Set<ClientFavori>();
    public DbSet<Fournisseur> Fournisseurs => Set<Fournisseur>();
    public DbSet<ArticleFournisseur> ArticleFournisseurs => Set<ArticleFournisseur>();

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<LigneDocument> LignesDocuments => Set<LigneDocument>();
    public DbSet<Reglement> Reglements => Set<Reglement>();
    public DbSet<AffectationReglement> AffectationsReglements => Set<AffectationReglement>();
    public DbSet<Consigne> Consignes => Set<Consigne>();
    public DbSet<SessionCaisse> SessionsCaisse => Set<SessionCaisse>();
    public DbSet<Depense> Depenses => Set<Depense>();

    public DbSet<ModeleDocument> ModelesDocuments => Set<ModeleDocument>();
    public DbSet<ModeleVersion> ModelesVersions => Set<ModeleVersion>();

    public DbSet<DocumentAchat> DocumentsAchats => Set<DocumentAchat>();
    public DbSet<LigneAchat> LignesAchats => Set<LigneAchat>();
    public DbSet<FraisApproche> FraisApproche => Set<FraisApproche>();
    public DbSet<ReglementFournisseur> ReglementsFournisseurs => Set<ReglementFournisseur>();
    public DbSet<AffectationReglementFournisseur> AffectationsReglementsFournisseurs => Set<AffectationReglementFournisseur>();

    public DbSet<Inventaire> Inventaires => Set<Inventaire>();
    public DbSet<LigneInventaire> LignesInventaires => Set<LigneInventaire>();

    public DbSet<CertificatGarantie> CertificatsGarantie => Set<CertificatGarantie>();
    public DbSet<RelanceClient> RelancesClients => Set<RelanceClient>();
    public DbSet<BonTransfert> BonsTransfert => Set<BonTransfert>();
    public DbSet<LigneTransfert> LignesTransfert => Set<LigneTransfert>();
    public DbSet<ImagePartagee> Images => Set<ImagePartagee>();
    public DbSet<TarifFournisseur> TarifsFournisseurs => Set<TarifFournisseur>();
    public DbSet<LigneTarifFournisseur> LignesTarifsFournisseurs => Set<LigneTarifFournisseur>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Tous les montants sont en centimes ; les quantités et poids sont redéfinis en millièmes plus bas.
        configurationBuilder.Properties<decimal>().HaveConversion<CentimesConverter>();
        configurationBuilder.Properties<EtatArticle>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TypeReference>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TypeZone>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TypeMouvement>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TypeClient>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<NiveauPrix>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TypeDocument>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<StatutDocument>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ModePaiement>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<StatutConsigne>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<Domain.Impression.TypeModele>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TypeAchat>().HaveConversion<string>().HaveMaxLength(20);
        if (EstPostgres)
        {
            // Textes sans distinction majuscules / minuscules (comme NOCASE et LIKE de SQLite) ; dates en UTC sans fuseau,
            // relues comme SQLite les rend (DateTimeKind non précisé).
            configurationBuilder.Properties<string>().HaveColumnType("citext");
            configurationBuilder.Properties<DateTime>().HaveConversion<DateSansFuseauConverter>().HaveColumnType("timestamp without time zone");
            configurationBuilder.Properties<DateTime?>().HaveConversion<DateSansFuseauConverter>().HaveColumnType("timestamp without time zone");
        }
        configurationBuilder.Properties<StatutAchat>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TypeFrais>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<RepartitionFrais>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<StatutInventaire>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<PerimetreInventaire>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Utilisateur>(e =>
        {
            e.ToTable("Utilisateurs");
            e.Property(x => x.NomUtilisateur).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.NomUtilisateur).IsUnique();
            e.Property(x => x.NomComplet).HasMaxLength(100).IsRequired();
            e.Property(x => x.MotDePasseHash).HasMaxLength(200).IsRequired();
            e.Property(x => x.Langue).HasMaxLength(5).HasDefaultValue("fr");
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

        modelBuilder.Entity<TarifFournisseur>(e =>
        {
            e.ToTable("TarifsFournisseurs");
            e.HasIndex(x => x.FournisseurId).IsUnique();
            e.Property(x => x.NomFichier).HasMaxLength(200);
            e.Property(x => x.Devise).HasMaxLength(5);
            e.Property(x => x.TauxChange).HasConversion<MilliemesConverter>();
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasOne(x => x.Fournisseur).WithMany().HasForeignKey(x => x.FournisseurId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.TarifId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LigneTarifFournisseur>(e =>
        {
            e.ToTable("LignesTarifsFournisseurs");
            e.Property(x => x.Reference).HasMaxLength(60).IsRequired();
            e.Property(x => x.ReferenceNormalisee).HasMaxLength(60).IsRequired();
            e.HasIndex(x => x.ReferenceNormalisee);
            e.HasIndex(x => x.ArticleId);
            e.Property(x => x.Designation).HasMaxLength(200);
            e.Property(x => x.DesignationRecherche).HasMaxLength(200);
            e.Property(x => x.Marque).HasMaxLength(80);
            e.Property(x => x.ReferencesOE).HasMaxLength(300);
            e.Property(x => x.ReferencesOENormalisees).HasMaxLength(320);
            e.Property(x => x.Conditionnement).HasConversion<MilliemesConverter>();
            e.Property(x => x.Disponibilite).HasMaxLength(40);
            e.HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ImagePartagee>(e =>
        {
            e.ToTable("Images");
            e.HasKey(x => x.Nom);
            e.Property(x => x.Nom).HasMaxLength(120);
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

        ConfigurerCatalogue(modelBuilder);
        ConfigurerStock(modelBuilder);
        ConfigurerTiers(modelBuilder);
        ConfigurerVentes(modelBuilder);
        ConfigurerModeles(modelBuilder);
        ConfigurerAchats(modelBuilder);
        ConfigurerInventaires(modelBuilder);
        ConfigurerApresVente(modelBuilder);

        foreach (var type in modelBuilder.Model.GetEntityTypes().Where(t => typeof(IVersionne).IsAssignableFrom(t.ClrType)))
            modelBuilder.Entity(type.ClrType).Property(nameof(IVersionne.Version)).IsConcurrencyToken();

        if (EstPostgres)
        {
            modelBuilder.HasPostgresExtension("citext");
            // NOCASE est propre à SQLite : citext fait déjà la même chose.
            foreach (var propriete in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()).Where(p => p.GetCollation() == "NOCASE"))
                propriete.SetCollation(null);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        MonterVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        MonterVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Chaque ligne versionnée modifiée passe à la version suivante (l'ancienne sert de contrôle).</summary>
    private void MonterVersions()
    {
        foreach (var entree in ChangeTracker.Entries<IVersionne>().Where(e => e.State == EntityState.Modified))
            entree.Entity.Version++;
    }

    private static void ConfigurerApresVente(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CertificatGarantie>(e =>
        {
            e.ToTable("CertificatsGarantie");
            e.Property(x => x.Numero).HasMaxLength(20);
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => x.LigneDocumentId);
            e.HasIndex(x => x.NumeroSerie);
            e.Property(x => x.DocumentNumero).HasMaxLength(20);
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Designation).HasMaxLength(200);
            e.Property(x => x.Reference).HasMaxLength(60);
            e.Property(x => x.ClientNom).HasMaxLength(150);
            e.Property(x => x.NumeroSerie).HasMaxLength(60);
            e.Property(x => x.Conditions).HasMaxLength(2000);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RelanceClient>(e =>
        {
            e.ToTable("RelancesClients");
            e.HasIndex(x => new { x.ClientId, x.DateUtc });
            e.Property(x => x.Documents).HasMaxLength(1000);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BonTransfert>(e =>
        {
            e.ToTable("BonsTransfert");
            e.Property(x => x.Numero).HasMaxLength(20);
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => x.DateUtc);
            e.Property(x => x.DepotSourceNom).HasMaxLength(80);
            e.Property(x => x.DepotDestinationNom).HasMaxLength(80);
            e.Property(x => x.Transporteur).HasMaxLength(150);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasOne<Depot>().WithMany().HasForeignKey(x => x.DepotSourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Depot>().WithMany().HasForeignKey(x => x.DepotDestinationId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.BonId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LigneTransfert>(e =>
        {
            e.ToTable("LignesTransfert");
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Designation).HasMaxLength(200);
            e.Property(x => x.Quantite).HasConversion<MilliemesConverter>();
            e.Property(x => x.EmplacementSource).HasMaxLength(30);
            e.Property(x => x.EmplacementDestination).HasMaxLength(30);
            e.HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigurerInventaires(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Inventaire>(e =>
        {
            e.ToTable("Inventaires");
            e.Property(x => x.Numero).HasMaxLength(20);
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => new { x.Statut, x.CreeLeUtc });
            e.Property(x => x.Libelle).HasMaxLength(120);
            e.Property(x => x.PerimetreValeur).HasMaxLength(40);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.Property(x => x.NomValidePar).HasMaxLength(50);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.InventaireId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LigneInventaire>(e =>
        {
            e.ToTable("LignesInventaires");
            e.HasIndex(x => new { x.InventaireId, x.ArticleId }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Designation).HasMaxLength(200);
            e.Property(x => x.Emplacement).HasMaxLength(40);
            e.Property(x => x.CompteePar).HasMaxLength(50);
            e.Property(x => x.QuantiteTheorique).HasConversion<MilliemesConverter>();
            e.Property(x => x.QuantiteComptee).HasConversion<MilliemesConverter>();
            e.HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigurerAchats(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DocumentAchat>(e =>
        {
            e.ToTable("DocumentsAchats");
            e.Property(x => x.Numero).HasMaxLength(20);
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => new { x.Type, x.Statut, x.DateUtc });
            e.HasIndex(x => new { x.FournisseurId, x.Statut });
            e.Property(x => x.FournisseurNom).HasMaxLength(150);
            e.Property(x => x.ReferenceFournisseur).HasMaxLength(60);
            e.Property(x => x.Devise).HasMaxLength(10);
            // Taux de change à 4 décimales (ex. 147,2350 DA pour 1 EUR) : en dix-millièmes.
            e.Property(x => x.TauxChange).HasConversion(v => (long)Math.Round(v * 10_000m), v => v / 10_000m);
            e.Property(x => x.Motif).HasMaxLength(200);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasOne(x => x.Fournisseur).WithMany().HasForeignKey(x => x.FournisseurId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DocumentAchat>().WithMany().HasForeignKey(x => x.CommandeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DocumentAchat>().WithMany().HasForeignKey(x => x.FactureId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ModeleVersion>().WithMany().HasForeignKey(x => x.ModeleVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Frais).WithOne().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LigneAchat>(e =>
        {
            e.ToTable("LignesAchats");
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Designation).HasMaxLength(200);
            e.Property(x => x.ReferenceFournisseur).HasMaxLength(60);
            e.Property(x => x.Emplacement).HasMaxLength(40);
            e.Property(x => x.Quantite).HasConversion<MilliemesConverter>();
            e.Property(x => x.PoidsUnitaireKg).HasConversion<MilliemesConverter>();
            e.HasIndex(x => x.ArticleId);
            e.HasIndex(x => x.LigneCommandeId);
            e.HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FraisApproche>(e =>
        {
            e.ToTable("FraisApproche");
            e.Property(x => x.Libelle).HasMaxLength(100);
        });

        modelBuilder.Entity<ReglementFournisseur>(e =>
        {
            e.ToTable("ReglementsFournisseurs");
            e.Property(x => x.Numero).HasMaxLength(20);
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => new { x.FournisseurId, x.DateUtc });
            e.Property(x => x.NumeroCheque).HasMaxLength(40);
            e.Property(x => x.Banque).HasMaxLength(80);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne(x => x.Fournisseur).WithMany().HasForeignKey(x => x.FournisseurId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SessionCaisse>().WithMany().HasForeignKey(x => x.SessionCaisseId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Affectations).WithOne().HasForeignKey(x => x.ReglementId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AffectationReglementFournisseur>(e =>
        {
            e.ToTable("AffectationsReglementsFournisseurs");
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigurerModeles(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ModeleDocument>(e =>
        {
            e.ToTable("ModelesDocuments");
            e.Property(x => x.Nom).HasMaxLength(80).IsRequired();
            e.Property(x => x.Depart).HasMaxLength(20);
            e.HasIndex(x => new { x.Type, x.Actif });
        });

        modelBuilder.Entity<ModeleVersion>(e =>
        {
            e.ToTable("ModelesVersions");
            e.HasIndex(x => new { x.ModeleId, x.Numero }).IsUnique();
            e.Property(x => x.Contenu).IsRequired();
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasOne(x => x.Modele).WithMany().HasForeignKey(x => x.ModeleId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigurerVentes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>(e =>
        {
            e.ToTable("Documents");
            e.Property(x => x.Numero).HasMaxLength(20);
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => new { x.Type, x.Statut, x.DateUtc });
            e.HasIndex(x => new { x.ClientId, x.Statut });
            e.Property(x => x.ClientNom).HasMaxLength(150);
            e.Property(x => x.ClientAdresse).HasMaxLength(300);
            e.Property(x => x.ClientIdentifiants).HasMaxLength(200);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Document>().WithMany().HasForeignKey(x => x.OrigineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Document>().WithMany().HasForeignKey(x => x.FactureId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<VehiculeClient>().WithMany().HasForeignKey(x => x.VehiculeClientId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ModeleVersion>().WithMany().HasForeignKey(x => x.ModeleVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LigneDocument>(e =>
        {
            e.ToTable("LignesDocuments");
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Designation).HasMaxLength(200).IsRequired();
            e.Property(x => x.Reference).HasMaxLength(60);
            e.Property(x => x.Emplacement).HasMaxLength(30);
            e.Property(x => x.Quantite).HasConversion<MilliemesConverter>();
            e.HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ArticleId);
        });

        modelBuilder.Entity<Reglement>(e =>
        {
            e.ToTable("Reglements");
            e.Property(x => x.Numero).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => new { x.ClientId, x.DateUtc });
            e.HasIndex(x => x.SessionCaisseId);
            e.Property(x => x.NumeroCheque).HasMaxLength(30);
            e.Property(x => x.Banque).HasMaxLength(60);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SessionCaisse>().WithMany().HasForeignKey(x => x.SessionCaisseId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Affectations).WithOne().HasForeignKey(x => x.ReglementId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AffectationReglement>(e =>
        {
            e.ToTable("AffectationsReglements");
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.DocumentId);
        });

        modelBuilder.Entity<Consigne>(e =>
        {
            e.ToTable("Consignes");
            e.Property(x => x.Quantite).HasConversion<MilliemesConverter>();
            e.HasIndex(x => new { x.ClientId, x.Statut });
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Article).WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Document>().WithMany().HasForeignKey(x => x.RetourDocumentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SessionCaisse>(e =>
        {
            e.ToTable("SessionsCaisse");
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.Property(x => x.Note).HasMaxLength(300);
            e.Property(x => x.NumeroZ).HasMaxLength(20);
            e.HasIndex(x => new { x.UtilisateurId, x.ClotureUtc });
        });

        modelBuilder.Entity<Depense>(e =>
        {
            e.ToTable("Depenses");
            e.Property(x => x.Categorie).HasMaxLength(60).IsRequired();
            e.Property(x => x.Note).HasMaxLength(300);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasIndex(x => x.DateUtc);
            e.HasOne<SessionCaisse>().WithMany().HasForeignKey(x => x.SessionCaisseId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigurerTiers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Client>(e =>
        {
            e.ToTable("Clients");
            e.Property(x => x.Code).HasMaxLength(20).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Nom).HasMaxLength(150).IsRequired();
            e.Property(x => x.NomRecherche).HasMaxLength(150).IsRequired();
            e.HasIndex(x => x.NomRecherche);
            e.Property(x => x.FormeJuridique).HasMaxLength(40);
            e.Property(x => x.Activite).HasMaxLength(100);
            e.Property(x => x.Contact).HasMaxLength(100);
            e.Property(x => x.Telephone).HasMaxLength(30);
            e.Property(x => x.Telephone2).HasMaxLength(30);
            e.Property(x => x.TelephonesRecherche).HasMaxLength(70);
            e.Property(x => x.Email).HasMaxLength(100);
            e.Property(x => x.Adresse).HasMaxLength(200);
            e.Property(x => x.Ville).HasMaxLength(80);
            e.Property(x => x.Rc).HasMaxLength(30);
            e.Property(x => x.Nif).HasMaxLength(30);
            e.Property(x => x.Nis).HasMaxLength(30);
            e.Property(x => x.Ai).HasMaxLength(30);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasMany(x => x.Vehicules).WithOne().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Favoris).WithOne().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VehiculeClient>(e =>
        {
            e.ToTable("VehiculesClients");
            e.Property(x => x.Immatriculation).HasMaxLength(30);
            e.Property(x => x.ImmatriculationRecherche).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.ImmatriculationRecherche);
            e.Property(x => x.Vin).HasMaxLength(30);
            e.Property(x => x.NumeroParc).HasMaxLength(20);
            e.Property(x => x.Moteur).HasMaxLength(60);
            e.Property(x => x.Notes).HasMaxLength(200);
            e.HasOne(x => x.ModeleVehicule).WithMany().HasForeignKey(x => x.ModeleVehiculeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ClientFavori>(e =>
        {
            e.ToTable("ClientFavoris");
            e.HasKey(x => new { x.ClientId, x.ArticleId });
            e.HasOne(x => x.Article).WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Fournisseur>(e =>
        {
            e.ToTable("Fournisseurs");
            e.Property(x => x.Code).HasMaxLength(20).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Nom).HasMaxLength(150).IsRequired();
            e.Property(x => x.NomRecherche).HasMaxLength(150).IsRequired();
            e.HasIndex(x => x.NomRecherche);
            e.Property(x => x.Contact).HasMaxLength(100);
            e.Property(x => x.Telephone).HasMaxLength(30);
            e.Property(x => x.Telephone2).HasMaxLength(30);
            e.Property(x => x.TelephonesRecherche).HasMaxLength(70);
            e.Property(x => x.Email).HasMaxLength(100);
            e.Property(x => x.Adresse).HasMaxLength(200);
            e.Property(x => x.Ville).HasMaxLength(80);
            e.Property(x => x.Pays).HasMaxLength(60).IsRequired();
            e.Property(x => x.Devise).HasMaxLength(5).IsRequired();
            e.Property(x => x.ConditionsPaiement).HasMaxLength(200);
            e.Property(x => x.Rc).HasMaxLength(30);
            e.Property(x => x.Nif).HasMaxLength(30);
            e.Property(x => x.Nis).HasMaxLength(30);
            e.Property(x => x.Ai).HasMaxLength(30);
            e.Property(x => x.Rib).HasMaxLength(40);
            e.Property(x => x.Notes).HasMaxLength(2000);
        });

        modelBuilder.Entity<ArticleFournisseur>(e =>
        {
            e.ToTable("ArticleFournisseurs");
            e.HasKey(x => new { x.ArticleId, x.FournisseurId });
            e.Property(x => x.ReferenceFournisseur).HasMaxLength(60);
            e.Property(x => x.ReferenceNormalisee).HasMaxLength(60).IsRequired();
            e.HasIndex(x => x.ReferenceNormalisee);
            e.HasIndex(x => x.FournisseurId);
            e.HasOne(x => x.Article).WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Fournisseur).WithMany().HasForeignKey(x => x.FournisseurId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigurerCatalogue(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Famille>(e =>
        {
            e.ToTable("Familles");
            e.Property(x => x.Nom).HasMaxLength(80).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => new { x.ParentId, x.Nom }).IsUnique();
            e.HasOne(x => x.Parent).WithMany(x => x.SousFamilles).HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MarqueFabricant>(e =>
        {
            e.ToTable("MarquesFabricants");
            e.Property(x => x.Nom).HasMaxLength(80).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => x.Nom).IsUnique();
        });

        modelBuilder.Entity<MarqueVehicule>(e =>
        {
            e.ToTable("MarquesVehicules");
            e.Property(x => x.Nom).HasMaxLength(80).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => x.Nom).IsUnique();
            e.HasMany(x => x.Modeles).WithOne(x => x.MarqueVehicule).HasForeignKey(x => x.MarqueVehiculeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ModeleVehicule>(e =>
        {
            e.ToTable("ModelesVehicules");
            e.Property(x => x.Nom).HasMaxLength(80).IsRequired().UseCollation("NOCASE");
            e.Property(x => x.Moteur).HasMaxLength(80);
            e.Property(x => x.Puissance).HasMaxLength(40);
            e.HasIndex(x => new { x.MarqueVehiculeId, x.Nom }).IsUnique();
        });

        modelBuilder.Entity<Article>(e =>
        {
            e.ToTable("Articles");
            e.Property(x => x.Code).HasMaxLength(40).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.CodeNormalise).HasMaxLength(40).IsRequired();
            e.HasIndex(x => x.CodeNormalise);
            e.Property(x => x.Designation).HasMaxLength(200).IsRequired();
            e.Property(x => x.DesignationRecherche).HasMaxLength(200).IsRequired();
            e.Property(x => x.Unite).HasMaxLength(10).IsRequired();
            e.Property(x => x.CodeBarres).HasMaxLength(40);
            e.HasIndex(x => x.CodeBarres);
            e.Property(x => x.Photo).HasMaxLength(260);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.StockQte).HasConversion<MilliemesConverter>();
            e.Property(x => x.StockMin).HasConversion<MilliemesConverter>();
            e.Property(x => x.StockMax).HasConversion<MilliemesConverter>();
            e.Property(x => x.PoidsKg).HasConversion<MilliemesConverter>();
            e.HasOne(x => x.Famille).WithMany().HasForeignKey(x => x.FamilleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.MarqueFabricant).WithMany().HasForeignKey(x => x.MarqueFabricantId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.References).WithOne().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Compatibilites).WithOne().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Composants).WithOne().HasForeignKey(x => x.KitId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Emplacements).WithOne().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ArticleReference>(e =>
        {
            e.ToTable("ArticleReferences");
            e.Property(x => x.Marque).HasMaxLength(80);
            e.Property(x => x.Numero).HasMaxLength(60).IsRequired();
            e.Property(x => x.NumeroNormalise).HasMaxLength(60).IsRequired();
            e.HasIndex(x => x.NumeroNormalise);
        });

        modelBuilder.Entity<ArticleCompatibilite>(e =>
        {
            e.ToTable("ArticleCompatibilites");
            e.Property(x => x.Note).HasMaxLength(200);
            e.HasOne(x => x.ModeleVehicule).WithMany().HasForeignKey(x => x.ModeleVehiculeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ModeleVehiculeId);
        });

        modelBuilder.Entity<KitComposant>(e =>
        {
            e.ToTable("KitComposants");
            e.HasKey(x => new { x.KitId, x.ComposantId });
            e.Property(x => x.Quantite).HasConversion<MilliemesConverter>();
            e.HasOne(x => x.Composant).WithMany().HasForeignKey(x => x.ComposantId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigurerStock(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Depot>(e =>
        {
            e.ToTable("Depots");
            e.Property(x => x.Code).HasMaxLength(10).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Nom).HasMaxLength(80).IsRequired();
            e.Property(x => x.Adresse).HasMaxLength(200);
        });

        modelBuilder.Entity<Zone>(e =>
        {
            e.ToTable("Zones");
            e.Property(x => x.Code).HasMaxLength(10).IsRequired().UseCollation("NOCASE");
            e.Property(x => x.Nom).HasMaxLength(80).IsRequired();
            e.HasIndex(x => new { x.DepotId, x.Code }).IsUnique();
            e.HasOne(x => x.Depot).WithMany().HasForeignKey(x => x.DepotId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Emplacement>(e =>
        {
            e.ToTable("Emplacements");
            e.Property(x => x.Code).HasMaxLength(30).IsRequired().UseCollation("NOCASE");
            e.HasIndex(x => new { x.DepotId, x.Code }).IsUnique();
            e.Property(x => x.Allee).HasMaxLength(10);
            e.Property(x => x.Travee).HasMaxLength(4);
            e.Property(x => x.Niveau).HasMaxLength(4);
            e.Property(x => x.Casier).HasMaxLength(4);
            e.Property(x => x.PoidsMax).HasConversion<MilliemesConverter>();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.HasOne(x => x.Depot).WithMany().HasForeignKey(x => x.DepotId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Zone).WithMany().HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ArticleEmplacement>(e =>
        {
            e.ToTable("ArticleEmplacements");
            e.HasKey(x => new { x.ArticleId, x.EmplacementId });
            e.Property(x => x.Quantite).HasConversion<MilliemesConverter>();
            e.HasOne(x => x.Emplacement).WithMany().HasForeignKey(x => x.EmplacementId).OnDelete(DeleteBehavior.Restrict);
            // Un seul emplacement principal par article : vérifié par ArticleService (un index unique
            // gênerait le déplacement de l'emplacement principal d'une ligne à l'autre dans la même sauvegarde).
            e.HasIndex(x => x.EmplacementId);
        });

        modelBuilder.Entity<MouvementStock>(e =>
        {
            e.ToTable("MouvementsStock");
            e.Property(x => x.Quantite).HasConversion<MilliemesConverter>();
            e.Property(x => x.StockApres).HasConversion<MilliemesConverter>();
            e.Property(x => x.Document).HasMaxLength(40);
            e.Property(x => x.Motif).HasMaxLength(200);
            e.Property(x => x.NomUtilisateur).HasMaxLength(50);
            e.HasOne(x => x.Article).WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ArticleId, x.DateUtc });
            e.HasIndex(x => x.DateUtc);
        });
    }
}
