using System.IO;
using Microsoft.Win32;
using TruckParts.Data;
using TruckParts.Domain;

namespace TruckParts.App.Infrastructure;

/// <summary>Activation de ce PC : son code, et la clé reçue du vendeur (enregistrée dans le dossier des données).</summary>
public static class Activation
{
    /// <summary>Code de ce PC, tiré de l'identifiant de son installation Windows (il change si Windows est réinstallé).</summary>
    public static string CodePoste()
    {
        string? identifiant = null;
        try
        {
            using var cle = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            identifiant = cle?.GetValue("MachineGuid") as string;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
        return Licence.CodePoste(string.IsNullOrWhiteSpace(identifiant) ? Environment.MachineName : identifiant);
    }

    public static bool EstActive(AppPaths chemins)
    {
        try
        {
            return File.Exists(chemins.CheminLicence) && Licence.Verifier(CodePoste(), File.ReadAllText(chemins.CheminLicence));
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            return false;
        }
    }

    /// <summary>Enregistre la clé si elle est bonne pour ce PC.</summary>
    public static bool Activer(AppPaths chemins, string cle)
    {
        if (!Licence.Verifier(CodePoste(), cle)) return false;
        Directory.CreateDirectory(chemins.DossierDonnees);
        File.WriteAllText(chemins.CheminLicence, Licence.Normaliser(cle));
        return true;
    }
}
