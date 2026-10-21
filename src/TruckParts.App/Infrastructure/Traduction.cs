using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using TruckParts.Domain;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Interface en arabe (option) : quand l'arabe est choisi, les fenêtres passent de droite à gauche et leurs textes
/// écrits dans les vues (titres, étiquettes, boutons, onglets, colonnes, bulles d'aide) sont traduits. Après chaque mise
/// en page d'une fenêtre, un passage (regroupé, en arrière-plan) parcourt ce qui est affiché — un onglet ouvert plus tard,
/// une liste déroulante, une grille — et traduit ce qui ne l'est pas encore. Les textes liés à des données (noms,
/// montants, saisies) ne sont pas touchés, ni les pages imprimées (aperçus, éditeur de modèles), marquées « Ignorer ».
/// </summary>
public static class Traduction
{
    public const string Francais = "fr";
    public const string Arabe = "ar";
    private static bool _branchee;

    public static string Langue { get; private set; } = Francais;
    public static bool EstArabe => Langue == Arabe;

    /// <summary>Une partie de l'écran à ne jamais traduire ni retourner (page imprimée). Héritée par les enfants.</summary>
    public static readonly DependencyProperty IgnorerProperty = DependencyProperty.RegisterAttached(
        "Ignorer", typeof(bool), typeof(Traduction), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static void SetIgnorer(DependencyObject element, bool valeur) => element.SetValue(IgnorerProperty, valeur);
    public static bool GetIgnorer(DependencyObject element) => (bool)element.GetValue(IgnorerProperty);

    /// <summary>Élément déjà vu (on ne le reparcourt pas à chaque mise en page).</summary>
    private static readonly DependencyProperty TraiteProperty = DependencyProperty.RegisterAttached("Traite", typeof(bool), typeof(Traduction));

    private static readonly DependencyProperty PassagePrevuProperty = DependencyProperty.RegisterAttached("PassagePrevu", typeof(bool), typeof(Traduction));

    /// <summary>Choisit la langue des fenêtres ouvertes ensuite.</summary>
    public static void Activer(string? langue)
    {
        Langue = langue == Arabe ? Arabe : Francais;
        if (_branchee) return;
        // Une fenêtre lève son propre Loaded : c'est là qu'on la retourne et qu'on suit ses mises en page.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) => Brancher(s as Window)), true);
        _branchee = true;
    }

    /// <summary>Le texte en arabe s'il est connu (sinon tel quel). Les phrases avec des valeurs variables restent en français.</summary>
    public static string T(string texte) => EstArabe ? Traductions.EnArabe(texte) ?? texte : texte;

    private static void Brancher(Window? fenetre)
    {
        if (!EstArabe || fenetre is null || GetIgnorer(fenetre)) return;
        fenetre.FlowDirection = FlowDirection.RightToLeft;
        Remplacer(fenetre, Window.TitleProperty);
        fenetre.LayoutUpdated += (_, _) => Prevoir(fenetre);
        Prevoir(fenetre);
    }

    /// <summary>Un seul passage par vague de mises en page.</summary>
    private static void Prevoir(Window fenetre)
    {
        if ((bool)fenetre.GetValue(PassagePrevuProperty)) return;
        fenetre.SetValue(PassagePrevuProperty, true);
        fenetre.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            fenetre.SetValue(PassagePrevuProperty, false);
            try
            {
                Parcourir(fenetre, new HashSet<DependencyObject>());
            }
            catch (Exception ex)
            {
                // Une traduction ne doit jamais arrêter l'application : l'écran reste en partie en français.
                JournalErreurs.Ecrire(ex);
            }
        });
    }

    private static void Parcourir(DependencyObject element, HashSet<DependencyObject> vus)
    {
        if (!vus.Add(element) || GetIgnorer(element)) return;
        if (!(bool)element.GetValue(TraiteProperty))
        {
            Traduire(element);
            // Une grille ou une liste peut recevoir de nouvelles colonnes ou lignes : on la revoit à chaque passage.
            if (element is not (DataGrid or ItemsControl)) element.SetValue(TraiteProperty, true);
        }
        if (element is Visual or System.Windows.Media.Media3D.Visual3D)
        {
            var n = VisualTreeHelper.GetChildrenCount(element);
            for (var i = 0; i < n; i++) Parcourir(VisualTreeHelper.GetChild(element, i), vus);
        }
        // L'arbre logique atteint aussi les contenus de fenêtres surgissantes (menus, listes déroulantes).
        foreach (var enfant in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>()) Parcourir(enfant, vus);
    }

    private static void Traduire(DependencyObject element)
    {
        switch (element)
        {
            case TextBlock bloc:
                if (!Lie(bloc, TextBlock.TextProperty) && bloc.Inlines.Count <= 1) Remplacer(bloc, TextBlock.TextProperty);
                else foreach (var run in bloc.Inlines.OfType<Run>().ToList()) Remplacer(run, Run.TextProperty);
                break;
            case DataGrid grille:
                foreach (var colonne in grille.Columns)
                    if (colonne.Header is string titre && Traductions.EnArabe(titre) is { } arabe) colonne.Header = arabe;
                break;
            case HeaderedContentControl entete:
                Remplacer(entete, HeaderedContentControl.HeaderProperty);
                Remplacer(entete, ContentControl.ContentProperty);
                break;
            case HeaderedItemsControl menu:
                Remplacer(menu, HeaderedItemsControl.HeaderProperty);
                break;
            case ContentControl controle:
                Remplacer(controle, ContentControl.ContentProperty);
                break;
        }
        if (element is FrameworkElement fe)
        {
            Remplacer(fe, FrameworkElement.ToolTipProperty);
            Remplacer(fe, Interface.IndiceProperty);
            if (fe is DataGrid) Remplacer(fe, Interface.TexteVideProperty);
        }
    }

    private static bool Lie(DependencyObject element, DependencyProperty propriete) =>
        BindingOperations.GetBindingExpressionBase(element, propriete) is not null;

    /// <summary>Remplace une propriété texte écrite dans la vue (jamais une liaison) par sa traduction.</summary>
    private static void Remplacer(DependencyObject element, DependencyProperty propriete)
    {
        if (Lie(element, propriete)) return;
        if (element.GetValue(propriete) is string texte && Traductions.EnArabe(texte) is { } arabe) element.SetValue(propriete, arabe);
    }
}
