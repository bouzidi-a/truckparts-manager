using Microsoft.Data.Sqlite;

namespace TruckParts.Data;

/// <summary>
/// Emplacement des fichiers de l'application sur le disque.
/// Par défaut : %LOCALAPPDATA%\TruckPartsManager. La variable d'environnement
/// TRUCKPARTS_DATA_DIR permet d'utiliser un autre dossier (tests, essais).
/// </summary>
public sealed class AppPaths
{
    public const string VariableDossier = "TRUCKPARTS_DATA_DIR";

    public AppPaths(string dossierDonnees)
    {
        DossierDonnees = Path.GetFullPath(dossierDonnees);
        Directory.CreateDirectory(DossierDonnees);
        Directory.CreateDirectory(DossierImages);
        Directory.CreateDirectory(DossierJournaux);
    }

    public static AppPaths ParDefaut()
    {
        var dossier = Environment.GetEnvironmentVariable(VariableDossier);
        if (string.IsNullOrWhiteSpace(dossier))
        {
            dossier = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TruckPartsManager");
        }
        return new AppPaths(dossier);
    }

    public string DossierDonnees { get; }
    public string CheminBase => Path.Combine(DossierDonnees, "truckparts.db");

    /// <summary>Base locale (SQLite) ou serveur du magasin (PostgreSQL) : réglage propre à ce PC.</summary>
    public string CheminConnexion => Path.Combine(DossierDonnees, "connexion.json");

    /// <summary>Copie des sauvegardes hors du magasin (dossier, phrase secrète chiffrée, dernier état) : réglage propre à ce PC.</summary>
    public string CheminCopieExterne => Path.Combine(DossierDonnees, "copie_externe.json");
    /// <summary>Clé d'activation de ce PC (elle ne vaut que pour lui).</summary>
    public string CheminLicence => Path.Combine(DossierDonnees, "licence.cle");
    public string DossierSauvegardesParDefaut => Path.Combine(DossierDonnees, "Sauvegardes");
    public string DossierImages => Path.Combine(DossierDonnees, "Images");
    public string DossierJournaux => Path.Combine(DossierDonnees, "Journaux");

    /// <summary>Copie d'une sauvegarde qui remplacera la base au prochain démarrage.</summary>
    public string CheminRestaurationEnAttente => Path.Combine(DossierDonnees, "restauration_en_attente.db");

    public string ChaineConnexion => new SqliteConnectionStringBuilder
    {
        DataSource = CheminBase,
        ForeignKeys = true,
    }.ToString();
}
