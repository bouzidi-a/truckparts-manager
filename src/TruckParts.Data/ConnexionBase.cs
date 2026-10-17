using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace TruckParts.Data;

public enum ModeBase
{
    /// <summary>Un seul PC : le fichier SQLite dans le dossier de données.</summary>
    Local,

    /// <summary>Plusieurs PC : la base PostgreSQL du PC serveur, sur le réseau du magasin.</summary>
    Serveur,
}

/// <summary>Où ce PC trouve la base (fichier connexion.json du dossier de données, propre à chaque PC).</summary>
public sealed class ConfigurationBase
{
    public ModeBase Mode { get; set; } = ModeBase.Local;
    public string Hote { get; set; } = "localhost";
    public int Port { get; set; } = 5432;
    public string Base { get; set; } = "truckparts";
    public string Utilisateur { get; set; } = "truckparts";

    /// <summary>Mot de passe chiffré pour la session Windows de ce PC (DPAPI) ; jamais en clair sur le disque.</summary>
    public string? MotDePasseChiffre { get; set; }

    /// <summary>Ce PC est celui où tourne PostgreSQL : il fait la sauvegarde automatique du jour.</summary>
    public bool EstServeur { get; set; }

    public string? LireMotDePasse() => SecretLocal.Lire(MotDePasseChiffre, Usage);

    public void DefinirMotDePasse(string? motDePasse) => MotDePasseChiffre = SecretLocal.Proteger(motDePasse, Usage);

    private const string Usage = "TruckParts.ConfigurationBase";

    public string ChaineNpgsql(int delaiSecondes = 8) => new NpgsqlConnectionStringBuilder
    {
        Host = Hote,
        Port = Port,
        Database = Base,
        Username = Utilisateur,
        Password = LireMotDePasse(),
        Timeout = delaiSecondes,
        // Le magasin travaille en continu : une connexion coupée (Wi-Fi, redémarrage du serveur) est refaite seule.
        KeepAlive = 30,
        ApplicationName = $"TruckParts {Environment.MachineName}",
    }.ToString();
}

/// <summary>
/// Un secret gardé dans un fichier de ce PC (mot de passe du serveur, phrase des copies de sauvegarde) : chiffré avec
/// DPAPI pour la session Windows, donc illisible sur un autre PC ou par un autre compte. Ailleurs que sous Windows
/// (tests sous Linux seulement), simplement encodé.
/// </summary>
public static class SecretLocal
{
    public static string? Proteger(string? secret, string usage)
    {
        if (string.IsNullOrEmpty(secret)) return null;
        var octets = Encoding.UTF8.GetBytes(secret);
        return Convert.ToBase64String(OperatingSystem.IsWindows()
            ? ProtectedData.Protect(octets, Encoding.UTF8.GetBytes(usage), DataProtectionScope.CurrentUser)
            : octets);
    }

    /// <returns>Null si absent, ou s'il a été copié depuis un autre PC ou une autre session (à retaper).</returns>
    public static string? Lire(string? protege, string usage)
    {
        if (string.IsNullOrEmpty(protege)) return null;
        try
        {
            var octets = Convert.FromBase64String(protege);
            return Encoding.UTF8.GetString(OperatingSystem.IsWindows()
                ? ProtectedData.Unprotect(octets, Encoding.UTF8.GetBytes(usage), DataProtectionScope.CurrentUser)
                : octets);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }
}

/// <summary>Lit et écrit connexion.json, et branche EF Core sur SQLite ou PostgreSQL.</summary>
public static class ConnexionBase
{
    /// <summary>Assemblage qui porte les migrations PostgreSQL (les migrations SQLite sont dans TruckParts.Data).</summary>
    public const string AssemblageMigrationsPostgres = "TruckParts.Data.Postgres";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static ConfigurationBase Lire(AppPaths chemins)
    {
        if (!File.Exists(chemins.CheminConnexion)) return new ConfigurationBase();
        try
        {
            return JsonSerializer.Deserialize<ConfigurationBase>(File.ReadAllText(chemins.CheminConnexion)) ?? new ConfigurationBase();
        }
        catch (JsonException)
        {
            return new ConfigurationBase();
        }
    }

    public static void Enregistrer(AppPaths chemins, ConfigurationBase config) =>
        File.WriteAllText(chemins.CheminConnexion, JsonSerializer.Serialize(config, Json));

    public static void Configurer(DbContextOptionsBuilder options, AppPaths chemins, ConfigurationBase config)
    {
        if (config.Mode == ModeBase.Serveur)
            ConfigurerPostgres(options, config.ChaineNpgsql());
        else
            options.UseSqlite(chemins.ChaineConnexion);
    }

    public static void ConfigurerPostgres(DbContextOptionsBuilder options, string chaine) =>
        options.UseNpgsql(chaine, o => o.MigrationsAssembly(AssemblageMigrationsPostgres))
            .AddInterceptors(VerrouEcriture.Instance);

    public static DbContextOptions<TruckPartsDbContext> OptionsPostgres(string chaine)
    {
        var options = new DbContextOptionsBuilder<TruckPartsDbContext>();
        ConfigurerPostgres(options, chaine);
        return options.Options;
    }

    public static DbContextOptions<TruckPartsDbContext> Options(AppPaths chemins, ConfigurationBase config)
    {
        var options = new DbContextOptionsBuilder<TruckPartsDbContext>();
        Configurer(options, chemins, config);
        return options.Options;
    }

    /// <summary>Essaie d'ouvrir la base du serveur (bouton « Tester la connexion »). Null si tout va bien, sinon l'explication.</summary>
    public static async Task<string?> TesterAsync(ConfigurationBase config)
    {
        try
        {
            await using var connexion = new NpgsqlConnection(config.ChaineNpgsql(5));
            await connexion.OpenAsync();
            return null;
        }
        catch (Exception ex)
        {
            return Expliquer(ex);
        }
    }

    /// <summary>Message en français pour les erreurs de réseau ou de base les plus courantes.</summary>
    public static string Expliquer(Exception ex) => ex switch
    {
        PostgresException { SqlState: "28P01" } => "Mot de passe ou utilisateur refusé par le serveur.",
        PostgresException { SqlState: "3D000" } => "La base n'existe pas sur le serveur (lancez d'abord PreparerServeur.ps1 sur le PC serveur).",
        PostgresException { SqlState: "28000" } => "Le serveur refuse ce PC (pg_hba.conf : ajoutez le réseau du magasin, voir PreparerServeur.ps1).",
        NpgsqlException { InnerException: TimeoutException } or TimeoutException => "Le serveur ne répond pas : vérifiez qu'il est allumé, son adresse, et le pare-feu (port 5432).",
        NpgsqlException { InnerException: System.Net.Sockets.SocketException s } => s.SocketErrorCode switch
        {
            System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.NoData => "Adresse du serveur inconnue sur le réseau.",
            System.Net.Sockets.SocketError.ConnectionRefused => "Le PC répond mais PostgreSQL n'écoute pas (service arrêté, ou listen_addresses).",
            _ => $"Réseau : {s.Message}",
        },
        _ => ex.InnerException is { } inner && ex is not PostgresException ? Expliquer(inner) : ex.Message,
    };
}

/// <summary>
/// PostgreSQL : chaque transaction d'écriture prend un verrou commun au début. Les validations (vente, réception,
/// numéro de document) de deux postes passent donc l'une après l'autre, comme sur un seul PC — sans numéro en double
/// ni stock faux. Les lectures (recherche, rapports) ne sont jamais bloquées.
/// </summary>
public sealed class VerrouEcriture : DbTransactionInterceptor
{
    public static readonly VerrouEcriture Instance = new();
    public const long Cle = 0x5452_5543_4B50; // « TRUCKP »

    public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        using var commande = Commande(connection, result);
        commande.ExecuteNonQuery();
        return result;
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData, DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        await using var commande = Commande(connection, result);
        await commande.ExecuteNonQueryAsync(cancellationToken);
        return result;
    }

    private static DbCommand Commande(DbConnection connection, DbTransaction transaction)
    {
        var commande = connection.CreateCommand();
        commande.Transaction = transaction;
        commande.CommandText = $"SELECT pg_advisory_xact_lock({Cle})";
        return commande;
    }
}
