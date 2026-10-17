using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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

/// <summary>
/// Une base neuve avec tous les services branchés dessus : un fichier SQLite dans un dossier temporaire, ou — si la
/// variable TRUCKPARTS_TEST_POSTGRES donne la connexion d'un serveur PostgreSQL de test — une base PostgreSQL neuve
/// (copiée d'un modèle déjà migré), pour passer les mêmes tests sur le mode plusieurs postes.
/// </summary>
public sealed class BaseDeTest : IDisposable
{
    public const string MotDePasseAdmin = "admin-test-123";
    public const string VariablePostgres = "TRUCKPARTS_TEST_POSTGRES";

    /// <summary>Connexion administrateur au serveur PostgreSQL de test, ou null (tests sur SQLite).</summary>
    public static string? ServeurPostgres { get; } = Environment.GetEnvironmentVariable(VariablePostgres) is { Length: > 0 } c ? c : null;

    public bool EstPostgres => ServeurPostgres is not null;
    private readonly string? _basePostgres;

    private sealed class Fabrique(DbContextOptions<TruckPartsDbContext> options) : IDbContextFactory<TruckPartsDbContext>
    {
        public TruckPartsDbContext CreateDbContext() => new(options);
    }

    public BaseDeTest()
    {
        Dossier = Path.Combine(Path.GetTempPath(), "truckparts-tests", Guid.NewGuid().ToString("N"));
        Chemins = new AppPaths(Dossier);
        DbContextOptions<TruckPartsDbContext> options;
        if (ServeurPostgres is null)
            options = new DbContextOptionsBuilder<TruckPartsDbContext>().UseSqlite(Chemins.ChaineConnexion).Options;
        else
        {
            _basePostgres = BasesPostgres.Creer();
            options = ConnexionBase.OptionsPostgres(BasesPostgres.Chaine(_basePostgres));
        }
        Fabrique_ = new Fabrique(options);
        using (var db = Fabrique_.CreateDbContext()) DatabaseInitializer.Initialiser(db);

        Audit = new AuditService(Fabrique_, Session, Horloge);
        Auth = new AuthService(Fabrique_, Hacheur, Session, Audit, Horloge);
        Utilisateurs = new UtilisateurService(Fabrique_, Hacheur, Session, Audit, Horloge);
        ConfigurationBase = new ConfigurationBase { Mode = EstPostgres ? ModeBase.Serveur : ModeBase.Local, EstServeur = true };
        Images = new ImagesService(Fabrique_, Chemins, ConfigurationBase);
        Parametres = new ParametresService(Fabrique_, Session, Audit, Chemins, Images);
        CopieExterne = new CopieExterneService(Chemins, Audit, Session, Horloge);
        Sauvegardes = new SauvegardeService(Chemins, Parametres, Session, Audit, Horloge, ConfigurationBase, Fabrique_, CopieExterne);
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
        Modeles = new ModeleService(Fabrique_, Session, Audit, Parametres, Chemins, Horloge, Images);
        Achats = new AchatService(Fabrique_, Session, Audit, Horloge);
        ReglementsFournisseurs = new ReglementFournisseurService(Fabrique_, Session, Audit, Horloge);
        Rapports = new RapportService(Fabrique_, Session, Horloge);
        Inventaires = new InventaireService(Fabrique_, Session, Audit, Horloge);
        Rangement = new RangementService(Fabrique_, Session, Audit, Parametres, Horloge);
        Garanties = new GarantieService(Fabrique_, Session, Audit, Parametres, Horloge);
        Relances = new RelanceService(Fabrique_, Session, Audit, Parametres, Horloge);
        Transferts = new TransfertService(Fabrique_, Session, Audit, Horloge);
        Nettoyage = new NettoyageService(Fabrique_, Session, Audit, Horloge);
        MiseEnService = new MiseEnServiceService(Fabrique_, Session, Audit, Horloge);
        Tarifs = new TarifsFournisseursService(Fabrique_, Session, Audit, Horloge);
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
    public CopieExterneService CopieExterne { get; }
    public ConfigurationBase ConfigurationBase { get; }
    public ImagesService Images { get; }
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
    public NettoyageService Nettoyage { get; }
    public MiseEnServiceService MiseEnService { get; }
    public TarifsFournisseursService Tarifs { get; }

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
        if (_basePostgres is not null) BasesPostgres.Supprimer(_basePostgres);
        try { Directory.Delete(Dossier, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

/// <summary>Bases PostgreSQL de test : un modèle migré une fois par lancement, puis une copie rapide par test.</summary>
internal static class BasesPostgres
{
    private const string Modele = "tp_test_modele";
    private static readonly object Verrou = new();
    private static bool _modelePret;

    public static string Chaine(string baseDeDonnees) =>
        new NpgsqlConnectionStringBuilder(BaseDeTest.ServeurPostgres) { Database = baseDeDonnees, Pooling = true }.ToString();

    public static string Creer()
    {
        var nom = "tp_test_" + Guid.NewGuid().ToString("N");
        lock (Verrou)
        {
            if (!_modelePret)
            {
                Executer($"DROP DATABASE IF EXISTS {Modele} WITH (FORCE)");
                Executer($"CREATE DATABASE {Modele}");
                using (var db = new TruckPartsDbContext(ConnexionBase.OptionsPostgres(Chaine(Modele))))
                    DatabaseInitializer.Initialiser(db);
                NpgsqlConnection.ClearAllPools();
                _modelePret = true;
            }
            // Une seule copie à la fois : PostgreSQL refuse de copier un modèle pendant qu'une autre copie le lit.
            Executer($"CREATE DATABASE {nom} TEMPLATE {Modele}");
        }
        return nom;
    }

    public static void Supprimer(string nom)
    {
        NpgsqlConnection.ClearAllPools();
        try { Executer($"DROP DATABASE IF EXISTS {nom} WITH (FORCE)"); } catch (NpgsqlException) { }
    }

    private static void Executer(string sql)
    {
        using var connexion = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(BaseDeTest.ServeurPostgres) { Database = "postgres", Pooling = false }.ToString());
        connexion.Open();
        using var commande = new NpgsqlCommand(sql, connexion);
        commande.ExecuteNonQuery();
    }
}
