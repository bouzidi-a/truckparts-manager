using System.IO;
using System.Management;
using Microsoft.Win32;
using TruckParts.Data;
using TruckParts.Domain;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Activation de ce PC : son code (tiré de trois éléments matériels), et la clé reçue du vendeur.
/// La clé reste bonne tant qu'au moins deux des trois éléments ne changent pas, pour qu'un disque ou une carte mère
/// remplacés n'obligent pas tout de suite à une nouvelle clé ; copier la clé sur un autre PC ne marche pas (aucun
/// élément ne correspond). Le fichier licence.cle garde le code signé puis la clé, sur deux lignes.
/// </summary>
public static class Activation
{
    // Valeurs par défaut que posent certaines cartes mères bon marché : à ignorer, elles ne distinguent pas les PC.
    private static readonly HashSet<string> Bidons = new(StringComparer.OrdinalIgnoreCase)
    {
        "", "0", "none", "null", "default string", "to be filled by o.e.m.", "to be filled by o.e.m",
        "not available", "not specified", "system serial number", "base board serial number", "123456789", "o.e.m.",
    };

    private static string? _code;

    /// <summary>Code de ce PC (calculé une seule fois : lire le matériel peut prendre un instant).</summary>
    public static string CodePoste() => _code ??= Licence.CodePoste(IdWindows(), IdCarteMere(), IdDisque());

    public static bool EstActive(AppPaths chemins)
    {
        try
        {
            if (!File.Exists(chemins.CheminLicence)) return false;
            var (code, cle) = Lire(chemins);
            return code is not null
                && Licence.Verifier(code, cle)
                && Licence.SegmentsEnCommun(code, CodePoste()) >= 2;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            return false;
        }
    }

    /// <summary>Enregistre la clé si elle est bonne pour ce PC (tous les segments), avec le code signé.</summary>
    public static bool Activer(AppPaths chemins, string cle)
    {
        var code = CodePoste();
        if (!Licence.Verifier(code, cle)) return false;
        Directory.CreateDirectory(chemins.DossierDonnees);
        File.WriteAllText(chemins.CheminLicence, code + "\n" + Licence.Normaliser(cle));
        return true;
    }

    private static (string? Code, string? Cle) Lire(AppPaths chemins)
    {
        var lignes = File.ReadAllLines(chemins.CheminLicence);
        return lignes.Length >= 2 ? (lignes[0].Trim(), lignes[1].Trim()) : (null, null);
    }

    private static string IdWindows()
    {
        try
        {
            using var cle = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            if (Propre(cle?.GetValue("MachineGuid") as string) is { } guid) return guid;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
        return Environment.MachineName;
    }

    private static string IdCarteMere() =>
        Wmi("Win32_BaseBoard", "SerialNumber") ?? Wmi("Win32_ComputerSystemProduct", "UUID") ?? "carte-mère-inconnue";

    private static string IdDisque() =>
        Wmi("Win32_DiskDrive", "SerialNumber") ?? Wmi("Win32_PhysicalMedia", "SerialNumber") ?? "disque-inconnu";

    /// <summary>Première valeur utilisable d'une propriété WMI (numéro de série…), ou null.</summary>
    private static string? Wmi(string classe, string propriete)
    {
        try
        {
            using var recherche = new ManagementObjectSearcher($"SELECT {propriete} FROM {classe}");
            foreach (var o in recherche.Get())
                if (Propre(o[propriete]?.ToString()) is { } valeur)
                    return valeur;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
        return null;
    }

    private static string? Propre(string? valeur)
    {
        var v = valeur?.Trim();
        return string.IsNullOrEmpty(v) || Bidons.Contains(v) ? null : v;
    }
}
