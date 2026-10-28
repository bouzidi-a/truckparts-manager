using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using TruckParts.Services.Impression;

namespace TruckParts.App.Infrastructure;

/// <summary>Un modèle proposé dans l'aperçu : le modèle d'origine du document, ou un autre modèle de son type.</summary>
public sealed record ChoixApercu(string Libelle, ModelePourImpression Modele)
{
    public override string ToString() => Libelle;
}

/// <summary>
/// Aperçu A4 avant impression (docs/11 §6) : le vendeur peut changer de modèle, imprimer, ou enregistrer en PDF.
/// L'aperçu montre la page entière ; l'imprimante reçoit la version « pour imprimante » (papier pré-imprimé, calibrage).
/// </summary>
public static class ApercuA4
{
    /// <param name="construire">Le document pour ce modèle ; le booléen vaut vrai pour l'imprimante.</param>
    /// <param name="apresImpression">Appelé avec le modèle imprimé (pour noter l'impression et la version).</param>
    public static void Afficher(string titre, IReadOnlyList<ChoixApercu> choix, int selection, Func<ChoixApercu, bool, FixedDocument> construire,
        string? imprimante, Action<ChoixApercu>? apresImpression = null, string? remarque = null)
    {
        var lecteur = new DocumentViewer { FlowDirection = FlowDirection.LeftToRight };
        Traduction.SetIgnorer(lecteur, true);
        var liste = new ComboBox { ItemsSource = choix, SelectedIndex = Math.Clamp(selection, 0, Math.Max(choix.Count - 1, 0)), MinWidth = 260, Margin = new Thickness(8, 0, 0, 0) };
        var imprimer = new Button { Content = "Imprimer", Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(8), IsDefault = true };
        var pdf = new Button { Content = "Enregistrer en PDF", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 8, 0, 8) };
        var pdfImprimante = RenduModele.ImprimantePdf();
        pdf.Visibility = pdfImprimante is null ? Visibility.Collapsed : Visibility.Visible;
        pdf.ToolTip = "Imprime sur « " + pdfImprimante + " » : Windows demande où enregistrer le fichier.";

        void Actualiser()
        {
            if (liste.SelectedItem is ChoixApercu c) lecteur.Document = construire(c, false);
        }
        liste.SelectionChanged += (_, _) => Actualiser();
        Actualiser();

        var barre = new DockPanel { LastChildFill = true };
        var droite = new StackPanel { Orientation = Orientation.Horizontal };
        droite.Children.Add(pdf);
        droite.Children.Add(imprimer);
        DockPanel.SetDock(droite, Dock.Right);
        barre.Children.Add(droite);
        var gauche = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        gauche.Children.Add(new TextBlock { Text = "Modèle :", VerticalAlignment = VerticalAlignment.Center });
        gauche.Children.Add(liste);
        if (remarque is not null)
            gauche.Children.Add(new TextBlock { Text = remarque, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Opacity = 0.75 });
        barre.Children.Add(gauche);

        var contenu = new DockPanel();
        DockPanel.SetDock(barre, Dock.Top);
        contenu.Children.Add(barre);
        contenu.Children.Add(lecteur);
        // La fenêtre tient dans l'écran (portable 1366 × 768 compris) et montre la page entière.
        var ecran = SystemParameters.WorkArea;
        var proprietaire = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var fenetre = new Window
        {
            Title = $"{titre} — aperçu",
            Width = Math.Min(960, ecran.Width - 40),
            Height = Math.Min(920, ecran.Height - 40),
            WindowStartupLocation = proprietaire is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = proprietaire,
            Content = contenu,
        };
        if (Application.Current?.TryFindResource("FenetreStyle") is Style style) fenetre.Style = style;
        fenetre.Loaded += (_, _) => lecteur.Dispatcher.BeginInvoke(lecteur.FitToHeight, System.Windows.Threading.DispatcherPriority.Background);
        liste.SelectionChanged += (_, _) => lecteur.Dispatcher.BeginInvoke(lecteur.FitToHeight, System.Windows.Threading.DispatcherPriority.Background);

        void Envoyer(string? vers, bool demander)
        {
            if (liste.SelectedItem is not ChoixApercu c) return;
            try
            {
                if (!RenduModele.Imprimer(construire(c, true), titre, vers, demander)) return;
                apresImpression?.Invoke(c);
                fenetre.Close();
            }
            catch (Exception ex) when (ex is System.Printing.PrintSystemException or InvalidOperationException)
            {
                JournalErreurs.Ecrire(ex);
                Dialogues.Erreur($"Impression impossible : {ex.Message}");
            }
        }
        imprimer.Click += (_, _) => Envoyer(imprimante, demander: true);
        pdf.Click += (_, _) => Envoyer(pdfImprimante, demander: false);
        fenetre.Show();
    }
}
