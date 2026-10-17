using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Securite;

namespace TruckParts.Services;

public sealed record FichierSauvegarde(string Nom, string Chemin, DateTime Date, long TailleOctets);

/// <summary>
/// Sauvegardes de la base : automatique (une par jour), manuelle, conservation des N dernières.
/// Base locale : copie du fichier SQLite, restauration appliquée au prochain démarrage (jamais pendant que la base est ouverte).
/// Serveur (plusieurs postes) : la base PostgreSQL est copiée dans un fichier SQLite du même format — une sauvegarde se
/// relit donc sur un seul PC comme sur le serveur — ; la sauvegarde automatique est faite par le PC serveur, et une
/// restauration remplace tout de suite les données du serveur.
/// </summary>
public sealed class SauvegardeService(
    AppPaths chemins,
    ParametresService parametres,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge,
    ConfigurationBase configBase,
    IDbContextFactory<TruckPartsDbContext> fabrique,
    CopieExterneService? copieExterne = null)
{
    /// <summary>Vrai quand la base est celle du serveur PostgreSQL.</summary>
    public bool SurServeur => configBase.Mode == ModeBase.Serveur;

    private const string Prefixe = "truckparts_";
    private const string FormatDate = "yyyy-MM-dd_HH-mm-ss";
    private static readonly byte[] EnteteSqlite = Encoding.ASCII.GetBytes("SQLite format 3\0");

    public Task<SauvegardeConfig> LireConfigAsync() => parametres.LireAsync<SauvegardeConfig>(ClesParametres.Sauvegarde);

    public string Dossier(SauvegardeConfig config) =>
        string.IsNullOrWhiteSpace(config.Dossier) ? chemins.DossierSauvegardesParDefaut : config.Dossier;

    public async Task<string> CreerAsync(string motif)
    {
        var config = await LireConfigAsync();
        var dossier = Dossier(config);
        Directory.CreateDirectory(dossier);

        var maintenant = horloge.GetLocalNow().DateTime;
        var destination = Path.Combine(dossier, $"{Prefixe}{maintenant.ToString(FormatDate, CultureInfo.InvariantCulture)}.db");
        // Deux sauvegardes dans la même seconde : la plus récente prend la seconde suivante, l'autre n'est jamais écrasée.
        while (File.Exists(destination))
        {
            maintenant = maintenant.AddSeconds(1);
            destination = Path.Combine(dossier, $"{Prefixe}{maintenant.ToString(FormatDate, CultureInfo.InvariantCulture)}.db");
        }

        if (SurServeur)
            await CopierServeurVersFichierAsync(destination);
        else
            await Task.Run(() =>
            {
                using var source = new SqliteConnection(chemins.ChaineConnexion);
                using var cible = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destination, Pooling = false }.ToString());
                source.Open();
                cible.Open();
                source.BackupDatabase(cible);
            });

        AppliquerConservation(dossier, config.NombreAConserver);
        await audit.EnregistrerAsync(AuditActions.SauvegardeCreee, "Sauvegarde", Path.GetFileName(destination), motif);
        // Copie chiffrée hors du magasin, si elle est activée : un échec est noté (alerte) sans empêcher la sauvegarde locale.
        if (copieExterne is not null) await copieExterne.CopierAsync(destination);
        return destination;
    }

    /// <summary>Crée la sauvegarde du jour si elle n'existe pas encore. Retourne son chemin, ou null.</summary>
    public async Task<string?> SauvegardeQuotidienneAsync()
    {
        var config = await LireConfigAsync();
        if (!config.Automatique) return null;
        // Plusieurs postes : seul le PC serveur fait la sauvegarde du jour (les autres n'ont pas de base à eux).
        if (SurServeur ? !configBase.EstServeur : !File.Exists(chemins.CheminBase)) return null;

        var aujourdhui = horloge.GetLocalNow().Date;
        if (Lister(config).Any(f => f.Date.Date == aujourdhui)) return null;
        return await CreerAsync("automatique");
    }

    public IReadOnlyList<FichierSauvegarde> Lister(SauvegardeConfig config)
    {
        var dossier = Dossier(config);
        if (!Directory.Exists(dossier)) return [];

        return Directory.EnumerateFiles(dossier, $"{Prefixe}*.db")
            .Select(chemin => (chemin, date: LireDate(chemin)))
            .Where(x => x.date is not null)
            .Select(x => new FichierSauvegarde(Path.GetFileName(x.chemin), x.chemin, x.date!.Value, new FileInfo(x.chemin).Length))
            .OrderByDescending(f => f.Date)
            .ToList();
    }

    /// <summary>Prépare la restauration d'une sauvegarde : elle remplacera la base au prochain démarrage.</summary>
    public async Task<Resultat> ProgrammerRestaurationAsync(string cheminSauvegarde)
    {
        if (!session.Peut(Permissions.SauvegardeGerer))
            return Resultat.Echec("Vous n'avez pas le droit de restaurer une sauvegarde.");
        if (!File.Exists(cheminSauvegarde)) return Resultat.Echec("Fichier introuvable.");
        if (!EstBaseSqlite(cheminSauvegarde)) return Resultat.Echec("Ce fichier n'est pas une sauvegarde valide.");
        if (SurServeur) return Resultat.Echec("Plusieurs postes : la restauration se fait tout de suite sur le serveur (RestaurerSurServeurAsync).");

        File.Copy(cheminSauvegarde, chemins.CheminRestaurationEnAttente, overwrite: true);
        await audit.EnregistrerAsync(AuditActions.RestaurationProgrammee, "Sauvegarde", Path.GetFileName(cheminSauvegarde));
        return Resultat.Succes;
    }

    /// <summary>
    /// Serveur : remplace tout de suite les données du serveur par celles d'une sauvegarde. Une sauvegarde
    /// « avant restauration » est faite d'abord. Les autres postes doivent être fermés (ils reliraient des données changées).
    /// </summary>
    public async Task<Resultat> RestaurerSurServeurAsync(string cheminSauvegarde, IProgress<string>? progres = null)
    {
        if (!session.Peut(Permissions.SauvegardeGerer))
            return Resultat.Echec("Vous n'avez pas le droit de restaurer une sauvegarde.");
        if (!SurServeur) return Resultat.Echec("Cette restauration ne concerne que la base du serveur.");
        if (!File.Exists(cheminSauvegarde)) return Resultat.Echec("Fichier introuvable.");
        if (!EstBaseSqlite(cheminSauvegarde)) return Resultat.Echec("Ce fichier n'est pas une sauvegarde valide.");

        // Copie d'abord : la sauvegarde de sécurité ne doit jamais toucher au fichier choisi.
        var temporaire = Path.Combine(Path.GetTempPath(), $"truckparts_restauration_{Guid.NewGuid():N}.db");
        File.Copy(cheminSauvegarde, temporaire);
        string securite;
        try
        {
            progres?.Report("Sauvegarde de sécurité des données actuelles…");
            securite = await CreerAsync("avant restauration");
            var options = new DbContextOptionsBuilder<TruckPartsDbContext>().UseSqlite(FichierSqlite(temporaire)).Options;
            await using var source = new TruckPartsDbContext(options);
            // Une sauvegarde d'une version plus ancienne est d'abord mise au niveau (sur la copie seulement).
            await source.Database.MigrateAsync();
            await using var cible = await fabrique.CreateDbContextAsync();
            await CopieBase.CopierAsync(source, cible, progres);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(temporaire);
        }
        await audit.EnregistrerAsync(AuditActions.RestaurationAppliquee, "Sauvegarde", Path.GetFileName(cheminSauvegarde),
            $"sur le serveur ; données d'avant gardées dans {Path.GetFileName(securite)}");
        return Resultat.Succes;
    }

    private async Task CopierServeurVersFichierAsync(string destination)
    {
        var options = new DbContextOptionsBuilder<TruckPartsDbContext>().UseSqlite(FichierSqlite(destination)).Options;
        try
        {
            await using var cible = new TruckPartsDbContext(options);
            await cible.Database.MigrateAsync();
            await using var source = await fabrique.CreateDbContextAsync();
            await CopieBase.CopierAsync(source, cible);
        }
        catch
        {
            SqliteConnection.ClearAllPools();
            File.Delete(destination); // jamais de sauvegarde à moitié faite dans la liste
            throw;
        }
        SqliteConnection.ClearAllPools();
    }

    private static string FichierSqlite(string chemin) =>
        new SqliteConnectionStringBuilder { DataSource = chemin, Pooling = false, ForeignKeys = true }.ToString();

    /// <summary>
    /// À appeler au démarrage, avant d'ouvrir la base. La base actuelle est gardée à côté
    /// (avant_restauration_….db) au cas où. Retourne vrai si une restauration a été appliquée.
    /// </summary>
    public static bool AppliquerRestaurationEnAttente(AppPaths chemins)
    {
        if (!File.Exists(chemins.CheminRestaurationEnAttente)) return false;

        SqliteConnection.ClearAllPools();
        if (File.Exists(chemins.CheminBase))
        {
            var copie = Path.Combine(chemins.DossierDonnees, $"avant_restauration_{DateTime.Now.ToString(FormatDate, CultureInfo.InvariantCulture)}.db");
            File.Move(chemins.CheminBase, copie);
        }
        foreach (var suffixe in new[] { "-wal", "-shm", "-journal" })
        {
            var annexe = chemins.CheminBase + suffixe;
            if (File.Exists(annexe)) File.Delete(annexe);
        }
        File.Move(chemins.CheminRestaurationEnAttente, chemins.CheminBase);
        return true;
    }

    private static void AppliquerConservation(string dossier, int nombre)
    {
        if (nombre < 1) return;
        var fichiers = Directory.EnumerateFiles(dossier, $"{Prefixe}*.db")
            .Select(c => (chemin: c, date: LireDate(c)))
            .Where(x => x.date is not null)
            .OrderByDescending(x => x.date)
            .Skip(nombre);
        foreach (var (chemin, _) in fichiers) File.Delete(chemin);
    }

    private static DateTime? LireDate(string chemin)
    {
        var nom = Path.GetFileNameWithoutExtension(chemin);
        return nom.StartsWith(Prefixe, StringComparison.Ordinal)
            && DateTime.TryParseExact(nom[Prefixe.Length..], FormatDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : null;
    }

    private static bool EstBaseSqlite(string chemin)
    {
        var entete = new byte[EnteteSqlite.Length];
        using var flux = File.OpenRead(chemin);
        return flux.Read(entete, 0, entete.Length) == entete.Length && entete.AsSpan().SequenceEqual(EnteteSqlite);
    }
}
