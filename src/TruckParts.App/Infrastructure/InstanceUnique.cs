using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Un seul TruckParts ouvert à la fois pour un même dossier de données : un deuxième clic sur l'icône ramène la fenêtre
/// déjà ouverte au lieu d'ouvrir une deuxième copie (deux copies qui créent la base en même temps se gênent, et deux
/// fenêtres de vente sur le même poste prêtent à confusion).
/// </summary>
public static class InstanceUnique
{
    private static Mutex? _verrou;

    /// <summary>Vrai si cette copie est la seule ; sinon la fenêtre de l'autre copie passe devant et il faut quitter.</summary>
    public static bool Prendre(string dossierDonnees)
    {
        var cle = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dossierDonnees.Trim().TrimEnd('\\').ToUpperInvariant())))[..16];
        _verrou = new Mutex(true, @"Local\TruckPartsManager-" + cle, out var seule);
        if (seule) return true;
        _verrou.Dispose();
        _verrou = null;
        MontrerAutreCopie();
        return false;
    }

    /// <summary>Avant une relance du programme : la nouvelle copie doit pouvoir démarrer.</summary>
    public static void Liberer()
    {
        if (_verrou is null) return;
        try
        {
            _verrou.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // pas détenu par ce fil : rien à libérer
        }
        _verrou.Dispose();
        _verrou = null;
    }

    private static void MontrerAutreCopie()
    {
        using var moi = Process.GetCurrentProcess();
        foreach (var autre in Process.GetProcessesByName(moi.ProcessName))
        {
            using (autre)
            {
                if (autre.Id == moi.Id || autre.MainWindowHandle == IntPtr.Zero) continue;
                if (IsIconic(autre.MainWindowHandle)) ShowWindow(autre.MainWindowHandle, 9); // SW_RESTORE
                SetForegroundWindow(autre.MainWindowHandle);
                return;
            }
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr fenetre);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr fenetre, int mode);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr fenetre);
}
