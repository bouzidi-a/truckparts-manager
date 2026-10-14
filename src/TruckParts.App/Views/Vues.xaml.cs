using System.Windows.Controls;
using System.Windows.Input;
using TruckParts.App.ViewModels;

namespace TruckParts.App.Views;

// Code associé aux vues des onglets : tout passe par les ViewModels, sauf les cases mot de passe.

public partial class TableauDeBordView : UserControl
{
    public TableauDeBordView() => InitializeComponent();
}

public partial class ModuleAVenirView : UserControl
{
    public ModuleAVenirView() => InitializeComponent();
}

public partial class SocieteView : UserControl
{
    public SocieteView() => InitializeComponent();
}

public partial class FiscaliteView : UserControl
{
    public FiscaliteView() => InitializeComponent();
}

public partial class RolesView : UserControl
{
    public RolesView() => InitializeComponent();
}

public partial class JournalAuditView : UserControl
{
    public JournalAuditView() => InitializeComponent();
}

public partial class SauvegardeView : UserControl
{
    public SauvegardeView() => InitializeComponent();
}

public partial class UtilisateursView : UserControl
{
    private UtilisateursViewModel? _vm;

    public UtilisateursView()
    {
        InitializeComponent();
        ChampMotDePasse.PasswordChanged += (_, _) =>
        {
            if (_vm is not null) _vm.MotDePasse = ChampMotDePasse.Password;
        };
        DataContextChanged += (_, _) =>
        {
            if (_vm is not null) _vm.MotDePasseAEffacer -= Effacer;
            _vm = DataContext as UtilisateursViewModel;
            if (_vm is not null) _vm.MotDePasseAEffacer += Effacer;
            ChampMotDePasse.Clear();
        };
    }

    private void Effacer(object? sender, EventArgs e) => ChampMotDePasse.Clear();
}

public partial class ArticlesView : UserControl
{
    public ArticlesView()
    {
        InitializeComponent();
        // La case de recherche a le curseur dès que l'onglet s'affiche ; flèche bas → la liste.
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true) Dispatcher.BeginInvoke(() => ChampRecherche.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        };
        ChampRecherche.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Down) return;
            Grille.Focus();
            e.Handled = true;
        };
        // La grille utilise Entrée pour passer à la ligne suivante : on l'intercepte pour ouvrir la fiche.
        Grille.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Return || DataContext is not ArticlesViewModel vm) return;
            vm.OuvrirCommand.Execute(null);
            e.Handled = true;
        };
    }
}

public partial class FicheArticleView : UserControl
{
    public FicheArticleView() => InitializeComponent();
}

public partial class ReferentielsView : UserControl
{
    public ReferentielsView() => InitializeComponent();
}

public partial class MouvementsView : UserControl
{
    public MouvementsView() => InitializeComponent();
}

public partial class EmplacementsView : UserControl
{
    public EmplacementsView() => InitializeComponent();
}

public partial class EtiquettesView : UserControl
{
    public EtiquettesView() => InitializeComponent();
}

public partial class ImportArticlesView : UserControl
{
    public ImportArticlesView() => InitializeComponent();
}

/// <summary>Liste de tiers : curseur dans la recherche, flèche bas → liste, Entrée dans la liste → fiche.</summary>
internal static class ListeAvecRecherche
{
    public static void Brancher(UserControl vue, TextBox recherche, DataGrid grille, Func<object?, System.Windows.Input.ICommand?> commandeOuvrir)
    {
        vue.IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true) vue.Dispatcher.BeginInvoke(() => recherche.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        };
        recherche.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Down) return;
            grille.Focus();
            e.Handled = true;
        };
        grille.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Return || commandeOuvrir(vue.DataContext) is not { } commande) return;
            commande.Execute(null);
            e.Handled = true;
        };
    }
}

public partial class ClientsView : UserControl
{
    public ClientsView()
    {
        InitializeComponent();
        ListeAvecRecherche.Brancher(this, ChampRecherche, Grille, dc => (dc as ClientsViewModel)?.OuvrirCommand);
    }
}

public partial class FicheClientView : UserControl
{
    public FicheClientView() => InitializeComponent();
}

public partial class FournisseursView : UserControl
{
    public FournisseursView()
    {
        InitializeComponent();
        ListeAvecRecherche.Brancher(this, ChampRecherche, Grille, dc => (dc as FournisseursViewModel)?.OuvrirCommand);
    }
}

public partial class FicheFournisseurView : UserControl
{
    public FicheFournisseurView() => InitializeComponent();
}

public partial class ImportTiersView : UserControl
{
    public ImportTiersView() => InitializeComponent();
}
