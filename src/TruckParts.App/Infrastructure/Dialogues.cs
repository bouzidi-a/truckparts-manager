using System.IO;
using System.Windows;

namespace TruckParts.App.Infrastructure;

/// <summary>Boîtes de message en français, rattachées à la fenêtre active.</summary>
public static class Dialogues
{
    private const string TitreApplication = "TruckParts Manager";

    private static Window? Proprietaire =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);

    public static void Info(string message) => Afficher(message, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Erreur(string message) => Afficher(message, MessageBoxButton.OK, MessageBoxImage.Error);

    public static bool Confirmer(string message) =>
        Afficher(message, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public const string FiltreExcel = "Classeur Excel (*.xlsx)|*.xlsx";
    public const string FiltreImages = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp";

    /// <summary>Choix d'un fichier à ouvrir ; null si l'utilisateur annule.</summary>
    public static string? ChoisirFichier(string titre, string filtre)
    {
        var dialogue = new Microsoft.Win32.OpenFileDialog { Title = titre, Filter = filtre, CheckFileExists = true };
        return dialogue.ShowDialog(Proprietaire) == true ? dialogue.FileName : null;
    }

    /// <summary>Choix de l'endroit où enregistrer un fichier ; null si l'utilisateur annule.</summary>
    public static string? ChoisirDestination(string titre, string filtre, string nomPropose)
    {
        var dialogue = new Microsoft.Win32.SaveFileDialog { Title = titre, Filter = filtre, FileName = nomPropose, OverwritePrompt = true };
        return dialogue.ShowDialog(Proprietaire) == true ? dialogue.FileName : null;
    }

    private static MessageBoxResult Afficher(string message, MessageBoxButton boutons, MessageBoxImage image)
    {
        message = Traduction.T(message);
        var options = Traduction.EstArabe ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : MessageBoxOptions.None;
        return Proprietaire is { } fenetre
            ? MessageBox.Show(fenetre, message, TitreApplication, boutons, image, MessageBoxResult.None, options)
            : MessageBox.Show(message, TitreApplication, boutons, image, MessageBoxResult.None, options);
    }
}

/// <summary>Écrit les erreurs inattendues dans Journaux\erreurs_AAAA-MM.log pour pouvoir les analyser.</summary>
public static class JournalErreurs
{
    public static string Dossier { get; set; } = Path.Combine(Path.GetTempPath(), "TruckPartsManager");

    public static void Ecrire(Exception? exception)
    {
        if (exception is null) return;
        try
        {
            Directory.CreateDirectory(Dossier);
            var fichier = Path.Combine(Dossier, $"erreurs_{DateTime.Now:yyyy-MM}.log");
            File.AppendAllText(fichier, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Le journal ne doit jamais faire planter l'application.
        }
    }
}
