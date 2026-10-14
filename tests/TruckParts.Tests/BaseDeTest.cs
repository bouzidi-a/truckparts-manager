using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Services;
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

    public TruckPartsDbContext Db() => Fabrique_.CreateDbContext();

    /// <summary>Crée le premier administrateur « admin » et ouvre sa session.</summary>
    public async Task ConnecterAdminAsync()
    {
        var resultat = await Auth.CreerPremierAdministrateurAsync("admin", "Administrateur Test", MotDePasseAdmin);
        Assert.True(resultat.Ok, resultat.Erreur);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(Dossier, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
