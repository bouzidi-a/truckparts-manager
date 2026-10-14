using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Securite;

namespace TruckParts.Services;

public sealed record FichierSauvegarde(string Nom, string Chemin, DateTime Date, long TailleOctets);

/// <summary>
/// Sauvegardes de la base : automatique (une par jour), manuelle, conservation des N dernières,
/// et restauration appliquée au prochain démarrage (jamais pendant que la base est ouverte).
/// </summary>
public sealed class SauvegardeService(
    AppPaths chemins,
    ParametresService parametres,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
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
        return destination;
    }

    /// <summary>Crée la sauvegarde du jour si elle n'existe pas encore. Retourne son chemin, ou null.</summary>
    public async Task<string?> SauvegardeQuotidienneAsync()
    {
        var config = await LireConfigAsync();
        if (!config.Automatique || !File.Exists(chemins.CheminBase)) return null;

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

        File.Copy(cheminSauvegarde, chemins.CheminRestaurationEnAttente, overwrite: true);
        await audit.EnregistrerAsync(AuditActions.RestaurationProgrammee, "Sauvegarde", Path.GetFileName(cheminSauvegarde));
        return Resultat.Succes;
    }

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
