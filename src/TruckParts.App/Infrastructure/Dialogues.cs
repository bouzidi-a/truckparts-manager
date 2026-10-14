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

    private static MessageBoxResult Afficher(string message, MessageBoxButton boutons, MessageBoxImage image) =>
        Proprietaire is { } fenetre
            ? MessageBox.Show(fenetre, message, TitreApplication, boutons, image)
            : MessageBox.Show(message, TitreApplication, boutons, image);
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
