using TruckParts.Data;
using TruckParts.Domain;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Contrôle discret de la licence, appelé à plusieurs endroits (démarrage, encaissement, impression) et pas seulement
/// au lancement : si quelqu'un enlève le contrôle du démarrage, les autres restent. Il ne bloque jamais le travail en
/// cours d'un vrai client ; il signale seulement, une fois, que la licence n'est pas vérifiée.
/// </summary>
public static class GardeLicence
{
    private static AppPaths? _chemins;
    private static bool _deja;

    public static void Demarrer(AppPaths chemins) => _chemins = chemins;

    /// <summary>Vrai si la licence et la clé publique du programme sont en ordre. Toute erreur de lecture passe pour « en ordre » (on ne pénalise pas un vrai client).</summary>
    public static bool EnOrdre()
    {
        try
        {
            return _chemins is null || (Licence.ClePubliqueIntacte() && Activation.EstActive(_chemins));
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            return true;
        }
    }

    /// <summary>Contrôle ponctuel : retourne un message à afficher une seule fois si la licence n'est pas vérifiée, sinon null.</summary>
    public static string? AVerifier()
    {
        if (_deja || EnOrdre()) return null;
        _deja = true;
        return "Licence non vérifiée sur ce PC. Contactez le vendeur pour réactiver le programme.";
    }
}
