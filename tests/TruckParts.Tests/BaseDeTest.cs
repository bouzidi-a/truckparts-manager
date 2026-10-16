using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Services.Achats;
using TruckParts.Services.Rapports;
using TruckParts.Services;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Etiquettes;
using TruckParts.Services.Impression;
using TruckParts.Services.Stock;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;
using TruckParts.Services.Securite;

namespace TruckParts.Tests;

/// <summary>Horloge contrôlée par le test (fuseau UTC pour des dates prévisibles).</summary>
public sealed class HorlogeDeTest(DateTimeOffset depart) : TimeProvider
{
    public DateTimeOffset Maintenant { get; set; } = depart;
    public override DateTimeOffset GetUtcNow() => Maintenant;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public void Avancer(TimeSpan duree) => Maintenant += duree;
}

/// <summary>Une base SQLite neuve dans un dossier temporaire, avec tous les services branchés dessus.</summary>
public sealed class BaseDeTest : IDisposable
{
    public const string MotDePasseAdmin = "admin-test-123";

    private sealed class Fabrique(DbContextOptions<TruckPartsDbContext> options) : IDbContextFactory<TruckPartsDbContext>
    {
        public TruckPartsDbContext CreateDbContext() => new(options);
    }

    public BaseDeTest()
    {
        Dossier = Path.Combine(Path.GetTempPath(), "truckparts-tests", Guid.NewGuid().ToString("N"));
        Chemins = new AppPaths(Dossier);
        var options = new DbContextOptionsBuilder<TruckPartsDbContext>().UseSqlite(Chemins.ChaineConnexion).Options;
        Fabrique_ = new Fabrique(options);
        using (var db = Fabrique_.CreateDbContext()) DatabaseInitializer.Initialiser(db);

        Audit = new AuditService(Fabrique_, Session, Horloge);
        Auth = new AuthService(Fabrique_, Hacheur, Session, Audit, Horloge);
        Utilisateurs = new UtilisateurService(Fabrique_, Hacheur, Session, Audit, Horloge);
        Parametres = new ParametresService(Fabrique_, Session, Audit, Chemins);
        Sauvegardes = new SauvegardeService(Chemins, Parametres, Session, Audit, Horloge);
        Numerotation = new NumerotationService(Fabrique_);
        Referentiels = new ReferentielService(Fabrique_, Session, Audit);
        Articles = new ArticleService(Fabrique_, Session, Audit, Horloge);
        Stock = new StockService(Fabrique_, Session, Audit, Horloge);
        Emplacements = new EmplacementService(Fabrique_, Session, Audit);
        Import = new ImportArticlesService(Fabrique_, Session, Audit, Horloge);
        Etiquettes = new EtiquetteService(Fabrique_);
        Clients = new ClientService(Fabrique_, Session, Audit, Parametres, Horloge);
        Fournisseurs = new FournisseurService(Fabrique_, Session, Audit, Horloge);
        ImportTiers = new ImportTiersService(Fabrique_, Session, Audit, Parametres, Horloge);
        Ventes = new VenteService(Fabrique_, Session, Audit, Horloge);
        Reglements = new ReglementService(Fabrique_, Session, Audit, Horloge);
        Caisse = new CaisseService(Fabrique_, Session, Audit, Horloge);
        Modeles = new ModeleService(Fabrique_, Session, Audit, Parametres, Chemins, Horloge);
        Achats = new AchatService(Fabrique_, Session, Audit, Horloge);
        ReglementsFournisseurs = new ReglementFournisseurService(Fabrique_, Session, Audit, Horloge);
        Rapports = new RapportService(Fabrique_, Session, Horloge);
        Inventaires = new InventaireService(Fabrique_, Session, Audit, Horloge);
        Rangement = new RangementService(Fabrique_, Session, Audit, Parametres, Horloge);
        Garanties = new GarantieService(Fabrique_, Session, Audit, Parametres, Horloge);
        Relances = new RelanceService(Fabrique_, Session, Audit, Parametres, Horloge);
        Transferts = new TransfertService(Fabrique_, Session, Audit, Horloge);
    }

    public string Dossier { get; }
    public AppPaths Chemins { get; }
    public IDbContextFactory<TruckPartsDbContext> Fabrique_ { get; }
    public HorlogeDeTest Horloge { get; } = new(new DateTimeOffset(2026, 10, 14, 9, 0, 0, TimeSpan.Zero));
    public SessionUtilisateur Session { get; } = new();
    public PasswordHasher Hacheur { get; } = new(iterations: 1_000);
    public AuditService Audit { get; }
    public AuthService Auth { get; }
    public UtilisateurService Utilisateurs { get; }
    public ParametresService Parametres { get; }
    public SauvegardeService Sauvegardes { get; }
    public NumerotationService Numerotation { get; }
    public ReferentielService Referentiels { get; }
    public ArticleService Articles { get; }
    public StockService Stock { get; }
    public EmplacementService Emplacements { get; }
    public ImportArticlesService Import { get; }
    public EtiquetteService Etiquettes { get; }
    public ClientService Clients { get; }
    public FournisseurService Fournisseurs { get; }
    public ImportTiersService ImportTiers { get; }
    public VenteService Ventes { get; }
    public ReglementService Reglements { get; }
    public CaisseService Caisse { get; }
    public ModeleService Modeles { get; }
    public AchatService Achats { get; }
    public ReglementFournisseurService ReglementsFournisseurs { get; }
    public RapportService Rapports { get; }
    public InventaireService Inventaires { get; }
    public RangementService Rangement { get; }
    public GarantieService Garanties { get; }
    public RelanceService Relances { get; }
    public TransfertService Transferts { get; }

    public TruckPartsDbContext Db() => Fabrique_.CreateDbContext();

    /// <summary>Crée le premier administrateur « admin » et ouvre sa session.</summary>
    public async Task ConnecterAdminAsync()
    {
        var resultat = await Auth.CreerPremierAdministrateurAsync("admin", "Administrateur Test", MotDePasseAdmin);
        Assert.True(resultat.Ok, resultat.Erreur);
    }

    /// <summary>Crée un employé avec le rôle demandé et ouvre sa session à la place de l'administrateur.</summary>
    public async Task ConnecterAvecRoleAsync(string roleCode)
    {
        var login = $"employe-{roleCode.ToLowerInvariant()}";
        using (var db = Db())
        {
            if (!db.Utilisateurs.Any(u => u.NomUtilisateur == login))
            {
                if (!Session.EstAdministrateur) await ConnecterAdminAsync();
                var role = db.Roles.Single(r => r.Code == roleCode);
                var resultat = await Utilisateurs.CreerAsync(login, "Employé Test", role.Id, "mot-de-passe-123");
                Assert.True(resultat.Ok, resultat.Erreur);
            }
        }
        RouvrirSession(login);
    }

    /// <summary>Ouvre directement la session d'un utilisateur existant (changement de vendeur au comptoir).</summary>
    public void RouvrirSession(string login)
    {
        using var db = Db();
        Session.Ouvrir(db.Utilisateurs.Include(u => u.Role).ThenInclude(r => r.Permissions).Single(u => u.NomUtilisateur == login));
    }

    /// <summary>Crée un article simple (connecté en administrateur) et renvoie son identifiant.</summary>
    public async Task<int> CreerArticleAsync(string code, string designation, params ReferenceSaisie[] references)
    {
        var resultat = await Articles.EnregistrerAsync(new ArticleFiche { Code = code, Designation = designation, References = [.. references] });
        Assert.True(resultat.Ok, resultat.Erreur);
        return resultat.Valeur;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(Dossier, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
