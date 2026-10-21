using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Boîtes de message rattachées à la fenêtre active, aux couleurs de l'application (thème clair ou sombre, arabe de
/// droite à gauche) : une icône, le message et les boutons (Entrée = bouton principal, Échap = annuler).
/// </summary>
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
        if (Application.Current?.TryFindResource("FenetreStyle") is not Style style)
            return MessageBox.Show(message, TitreApplication, boutons, image);

        var proprietaire = Proprietaire;
        var resultat = boutons == MessageBoxButton.YesNo ? MessageBoxResult.No : MessageBoxResult.OK;
        var fenetre = new Window
        {
            Title = TitreApplication,
            Style = style,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            MinWidth = 420,
            MaxWidth = 600,
            ShowInTaskbar = proprietaire is null,
            Owner = proprietaire,
            WindowStartupLocation = proprietaire is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
        };
        fenetre.SetResourceReference(Control.BackgroundProperty, "B.Surface");

        var (glyphe, fond, couleur) = image switch
        {
            MessageBoxImage.Error => ("\uEA39", "B.DangerDoux", "B.Danger"),
            MessageBoxImage.Question => ("\uE9CE", "B.AccentDoux", "B.Accent"),
            MessageBoxImage.Warning => ("\uE7BA", "B.AvertissementDoux", "B.Avertissement"),
            _ => ("\uE946", "B.AccentDoux", "B.Accent"),
        };
        var icone = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), VerticalAlignment = VerticalAlignment.Top };
        icone.SetResourceReference(Border.BackgroundProperty, fond);
        var symbole = new TextBlock
        {
            Text = glyphe,
            FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        symbole.SetResourceReference(TextBlock.FontFamilyProperty, "Police.Icones");
        symbole.SetResourceReference(TextBlock.ForegroundProperty, couleur);
        icone.Child = symbole;
        var texte = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 21, Margin = new Thickness(16, 8, 0, 0) };
        var haut = new DockPanel { Margin = new Thickness(24, 22, 28, 22) };
        haut.Children.Add(icone);
        haut.Children.Add(texte);

        var pied = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        Button Bouton(string libelle, MessageBoxResult valeur, bool principal, bool annule)
        {
            var b = new Button { Content = Traduction.T(libelle), MinWidth = 96, Margin = new Thickness(8, 0, 0, 0), IsDefault = principal, IsCancel = annule };
            if (principal) b.SetResourceReference(FrameworkElement.StyleProperty, "BoutonPrincipal");
            b.Click += (_, _) =>
            {
                resultat = valeur;
                fenetre.Close();
            };
            pied.Children.Add(b);
            return b;
        }
        Button focus;
        if (boutons == MessageBoxButton.YesNo)
        {
            Bouton("Non", MessageBoxResult.No, false, true);
            focus = Bouton("Oui", MessageBoxResult.Yes, true, false);
        }
        else focus = Bouton("OK", MessageBoxResult.OK, true, true);
        var barre = new Border { Padding = new Thickness(20, 12, 20, 12), BorderThickness = new Thickness(0, 1, 0, 0), Child = pied };
        barre.SetResourceReference(Border.BackgroundProperty, "B.SurfaceAlt");
        barre.SetResourceReference(Border.BorderBrushProperty, "B.Bordure");

        var contenu = new DockPanel();
        DockPanel.SetDock(barre, Dock.Bottom);
        contenu.Children.Add(barre);
        contenu.Children.Add(haut);
        fenetre.Content = contenu;
        fenetre.Loaded += (_, _) => focus.Focus();

        if (image == MessageBoxImage.Error) SystemSounds.Hand.Play();
        else if (image == MessageBoxImage.Warning) SystemSounds.Exclamation.Play();
        fenetre.ShowDialog();
        return resultat;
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
