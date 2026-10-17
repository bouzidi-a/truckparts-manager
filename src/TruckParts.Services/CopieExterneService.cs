using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services;

/// <summary>Réglage et dernier état de la copie hors du magasin, propres à ce PC (copie_externe.json).</summary>
public sealed class ConfigCopieExterne
{
    public bool Active { get; set; }
    public string? Dossier { get; set; }
    public int NombreAConserver { get; set; } = 30;

    /// <summary>Phrase secrète chiffrée pour la session Windows (DPAPI) ; elle n'est jamais écrite en clair.</summary>
    public string? PhraseProtegee { get; set; }

    public DateTime? DerniereTentativeUtc { get; set; }
    public DateTime? DerniereReussiteUtc { get; set; }
    public string? DernierFichier { get; set; }
    public string? DerniereErreur { get; set; }
}

public sealed record CopieTrouvee(string Nom, string Chemin, DateTime Date, long TailleOctets);

/// <summary>
/// Copie hors du magasin (option) : chaque sauvegarde est aussi écrite, chiffrée, dans un second endroit — un dossier
/// Google Drive ou OneDrive (que leur application envoie sur internet), une clé USB ou un partage réseau. Si le PC
/// brûle ou est volé, les données sont ailleurs ; sans la phrase secrète, la copie est illisible.
/// </summary>
public sealed class CopieExterneService(AppPaths chemins, AuditService audit, SessionUtilisateur session, TimeProvider horloge)
{
    public const string SousDossier = "TruckParts Sauvegardes";
    public const int LongueurPhraseMinimum = 10;
    private const string Usage = "TruckParts.CopieExterne";
    private const string Prefixe = "truckparts_";
    private const string FormatDate = "yyyy-MM-dd_HH-mm-ss";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private static readonly SemaphoreSlim Verrou = new(1, 1);

    public ConfigCopieExterne Lire()
    {
        if (!File.Exists(chemins.CheminCopieExterne)) return new ConfigCopieExterne();
        try
        {
            return JsonSerializer.Deserialize<ConfigCopieExterne>(File.ReadAllText(chemins.CheminCopieExterne)) ?? new ConfigCopieExterne();
        }
        catch (JsonException)
        {
            return new ConfigCopieExterne();
        }
    }

    private void Ecrire(ConfigCopieExterne config) => File.WriteAllText(chemins.CheminCopieExterne, JsonSerializer.Serialize(config, Json));

    /// <summary>La phrase est-elle connue sur ce PC (sinon, à retaper : config copiée d'ailleurs ou autre session Windows) ?</summary>
    public bool PhraseConnue => SecretLocal.Lire(Lire().PhraseProtegee, Usage) is not null;

    /// <param name="phrase">Vide = garder la phrase actuelle.</param>
    public async Task<Resultat> ConfigurerAsync(bool active, string? dossier, int nombreAConserver, string? phrase)
    {
        if (!session.Peut(Permissions.SauvegardeGerer)) return Resultat.Echec("Vous n'avez pas le droit de gérer les sauvegardes.");
        var config = Lire();
        if (nombreAConserver is < 1 or > 365) return Resultat.Echec("Le nombre de copies à garder est entre 1 et 365.");
        if (!string.IsNullOrEmpty(phrase) && phrase.Length < LongueurPhraseMinimum)
            return Resultat.Echec($"La phrase secrète fait au moins {LongueurPhraseMinimum} caractères (par exemple trois mots et un nombre).");
        if (active)
        {
            if (string.IsNullOrWhiteSpace(dossier)) return Resultat.Echec("Choisissez le dossier de la copie (Google Drive, OneDrive, clé USB ou partage réseau).");
            if (string.IsNullOrEmpty(phrase) && SecretLocal.Lire(config.PhraseProtegee, Usage) is null)
                return Resultat.Echec("Choisissez la phrase secrète des copies (et notez-la sur papier : sans elle, une copie ne se relit pas).");
            if (Tester(dossier!) is { } probleme) return Resultat.Echec(probleme);
            if (Path.GetFullPath(dossier!).TrimEnd('\\', '/').Equals(Path.GetFullPath(chemins.DossierDonnees).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                return Resultat.Echec("Choisissez un autre endroit que le dossier de l'application : la copie doit être hors de ce PC.");
        }
        var ancienDossier = config.Dossier;
        config.Active = active;
        config.Dossier = string.IsNullOrWhiteSpace(dossier) ? null : dossier.Trim();
        config.NombreAConserver = nombreAConserver;
        if (!string.IsNullOrEmpty(phrase)) config.PhraseProtegee = SecretLocal.Proteger(phrase, Usage);
        if (ancienDossier != config.Dossier) config.DerniereReussiteUtc = null;
        Ecrire(config);
        await audit.EnregistrerAsync(AuditActions.CopieExterne, "Sauvegarde", null,
            active ? $"activée vers {config.Dossier}{(string.IsNullOrEmpty(phrase) ? "" : " (nouvelle phrase secrète)")}" : "désactivée");
        return Resultat.Succes;
    }

    /// <summary>Le dossier existe-t-il et peut-on y écrire ? Null si oui, sinon l'explication.</summary>
    public static string? Tester(string dossier)
    {
        try
        {
            if (!Directory.Exists(dossier))
            {
                var parent = Path.GetDirectoryName(Path.GetFullPath(dossier));
                if (parent is null || !Directory.Exists(parent)) return $"Le dossier {dossier} n'existe pas (clé USB débranchée ? lecteur réseau absent ?).";
                Directory.CreateDirectory(dossier);
            }
            var essai = Path.Combine(dossier, $".essai_{Guid.NewGuid():N}");
            File.WriteAllText(essai, "TruckParts");
            File.Delete(essai);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return $"Impossible d'écrire dans {dossier} : {ex.Message}";
        }
    }

    /// <summary>
    /// Chiffre une sauvegarde dans le dossier de copie (rien si la copie n'est pas activée). Écrit d'abord un fichier
    /// temporaire, le relit pour vérifier, puis le renomme : jamais de copie à moitié écrite. L'échec est noté (alerte).
    /// </summary>
    public async Task<Resultat<string?>> CopierAsync(string cheminSauvegarde)
    {
        var config = Lire();
        if (!config.Active || string.IsNullOrWhiteSpace(config.Dossier)) return Resultat<string?>.Succes(null);
        await Verrou.WaitAsync();
        try
        {
            var maintenant = horloge.GetUtcNow().UtcDateTime;
            config.DerniereTentativeUtc = maintenant;
            try
            {
                var phrase = SecretLocal.Lire(config.PhraseProtegee, Usage)
                    ?? throw new InvalidOperationException("la phrase secrète n'est pas connue sur ce PC (à retaper dans Paramètres › Sauvegarde).");
                if (Tester(config.Dossier) is { } probleme) throw new IOException(probleme);
                var nom = Path.GetFileNameWithoutExtension(cheminSauvegarde) + ChiffrementSauvegarde.Extension;
                var destination = Path.Combine(config.Dossier, nom);
                var temporaire = destination + ".partiel";
                await Task.Run(() =>
                {
                    using (var source = new FileStream(cheminSauvegarde, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var cible = new FileStream(temporaire, FileMode.Create, FileAccess.Write))
                        ChiffrementSauvegarde.Chiffrer(source, cible, phrase);
                    using (var verification = new FileStream(temporaire, FileMode.Open, FileAccess.Read))
                        ChiffrementSauvegarde.Dechiffrer(verification, Stream.Null, phrase);
                    File.Move(temporaire, destination, overwrite: true);
                });
                AppliquerConservation(config.Dossier, config.NombreAConserver);
                config.DerniereReussiteUtc = maintenant;
                config.DernierFichier = nom;
                config.DerniereErreur = null;
                Ecrire(config);
                await audit.EnregistrerAsync(AuditActions.CopieExterne, "Sauvegarde", nom, $"copie chiffrée dans {config.Dossier}");
                return Resultat<string?>.Succes(destination);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or CryptographicException)
            {
                config.DerniereErreur = ex.Message;
                Ecrire(config);
                await audit.EnregistrerAsync(AuditActions.CopieExterne, "Sauvegarde", null, $"ÉCHEC : {ex.Message}");
                return Resultat<string?>.Echec($"La copie hors du magasin a échoué : {ex.Message}");
            }
        }
        finally
        {
            Verrou.Release();
        }
    }

    /// <summary>Alerte à montrer (tableau de bord, sauvegardes) si la copie est activée mais n'est pas à jour.</summary>
    public string? Alerte()
    {
        var c = Lire();
        if (!c.Active) return null;
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        if (c.DerniereErreur is not null && c.DerniereTentativeUtc >= (c.DerniereReussiteUtc ?? DateTime.MinValue))
            return $"La dernière copie hors du magasin a échoué : {c.DerniereErreur}";
        if (c.DerniereReussiteUtc is null) return "Aucune copie hors du magasin n'a encore été faite : « Copier maintenant » dans Paramètres › Sauvegarde.";
        if (maintenant - c.DerniereReussiteUtc.Value > TimeSpan.FromDays(2))
            return $"Pas de copie hors du magasin depuis le {c.DerniereReussiteUtc.Value.ToLocalTime():dd/MM/yyyy} : vérifiez la clé USB ou le dossier de synchronisation.";
        return null;
    }

    public IReadOnlyList<CopieTrouvee> Lister(string? dossier = null)
    {
        var d = dossier ?? Lire().Dossier;
        if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d)) return [];
        return Directory.EnumerateFiles(d, $"{Prefixe}*{ChiffrementSauvegarde.Extension}")
            .Select(c => (chemin: c, date: LireDate(c)))
            .Where(x => x.date is not null)
            .Select(x => new CopieTrouvee(Path.GetFileName(x.chemin), x.chemin, x.date!.Value, new FileInfo(x.chemin).Length))
            .OrderByDescending(c => c.Date).ToList();
    }

    /// <summary>
    /// Déchiffre une copie (avec la phrase tapée) dans un fichier .db temporaire, prêt pour la restauration habituelle.
    /// Le fichier temporaire est à supprimer par l'appelant.
    /// </summary>
    public async Task<Resultat<string>> DechiffrerAsync(string cheminCopie, string phrase)
    {
        if (!session.Peut(Permissions.SauvegardeGerer)) return Resultat<string>.Echec("Vous n'avez pas le droit de restaurer une sauvegarde.");
        if (!File.Exists(cheminCopie)) return Resultat<string>.Echec("Fichier introuvable.");
        var temporaire = Path.Combine(Path.GetTempPath(), $"truckparts_copie_{Guid.NewGuid():N}.db");
        try
        {
            await Task.Run(() =>
            {
                using var source = new FileStream(cheminCopie, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var cible = new FileStream(temporaire, FileMode.Create, FileAccess.Write);
                ChiffrementSauvegarde.Dechiffrer(source, cible, phrase);
            });
            return Resultat<string>.Succes(temporaire);
        }
        catch (Exception ex) when (ex is CryptographicException or InvalidDataException)
        {
            File.Delete(temporaire);
            return Resultat<string>.Echec(ex is InvalidDataException
                ? ex.Message
                : "Phrase secrète incorrecte, ou copie abîmée / incomplète (essayez une autre copie).");
        }
    }

    /// <summary>Dossiers où mettre la copie : Google Drive, OneDrive, Dropbox, clés USB branchées.</summary>
    public static IReadOnlyList<string> Suggestions()
    {
        var profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidats = new List<string?>
        {
            Environment.GetEnvironmentVariable("OneDrive"), Environment.GetEnvironmentVariable("OneDriveCommercial"),
            Environment.GetEnvironmentVariable("OneDriveConsumer"), Path.Combine(profil, "Google Drive"), Path.Combine(profil, "Dropbox"),
        };
        foreach (var lecteur in DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            candidats.Add(Path.Combine(lecteur.RootDirectory.FullName, "Mon Drive"));
            candidats.Add(Path.Combine(lecteur.RootDirectory.FullName, "My Drive"));
            if (lecteur.DriveType == DriveType.Removable) candidats.Add(lecteur.RootDirectory.FullName);
        }
        return candidats.Where(c => !string.IsNullOrWhiteSpace(c) && Directory.Exists(c))
            .Select(c => Path.Combine(c!, SousDossier)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void AppliquerConservation(string dossier, int nombre)
    {
        foreach (var vieux in Directory.EnumerateFiles(dossier, $"{Prefixe}*{ChiffrementSauvegarde.Extension}")
                     .Select(c => (chemin: c, date: LireDate(c))).Where(x => x.date is not null)
                     .OrderByDescending(x => x.date).Skip(nombre))
            File.Delete(vieux.chemin);
    }

    private static DateTime? LireDate(string chemin)
    {
        var nom = Path.GetFileNameWithoutExtension(chemin);
        return nom.StartsWith(Prefixe, StringComparison.Ordinal)
            && DateTime.TryParseExact(nom[Prefixe.Length..], FormatDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : null;
    }
}
