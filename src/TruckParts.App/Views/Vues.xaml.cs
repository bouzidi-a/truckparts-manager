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
    public SauvegardeView()
    {
        InitializeComponent();
        // Les phrases secrètes ne passent jamais par une liaison (elles restent hors du texte de l'écran).
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is not SauvegardeViewModel vm) return;
            ChampPhrase.PasswordChanged += (_, _) => vm.PhraseNouvelle = ChampPhrase.Password;
            ChampConfirmation.PasswordChanged += (_, _) => vm.PhraseConfirmation = ChampConfirmation.Password;
            ChampPhraseRestauration.PasswordChanged += (_, _) => vm.PhraseRestauration = ChampPhraseRestauration.Password;
            vm.PhrasesEffacees += (_, _) =>
            {
                ChampPhrase.Clear();
                ChampConfirmation.Clear();
                ChampPhraseRestauration.Clear();
            };
        };
    }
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
        // Clic droit sur une ligne : elle devient l'article choisi avant que le menu s'ouvre.
        Grille.PreviewMouseRightButtonDown += (_, e) =>
        {
            var element = e.OriginalSource as System.Windows.DependencyObject;
            while (element is not null and not DataGridRow) element = System.Windows.Media.VisualTreeHelper.GetParent(element);
            if (element is DataGridRow ligne) ligne.IsSelected = true;
        };
        // La case de recherche a le curseur dès que l'onglet s'affiche ; flèche bas → la liste.
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true) Dispatcher.BeginInvoke(() => ChampRecherche.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        };
        // ↑ ↓ dans la recherche changent l'article choisi sans quitter la case.
        ChampRecherche.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Down or Key.Up) || DataContext is not ArticlesViewModel vm) return;
            vm.ChoisirVoisin(e.Key == Key.Down ? 1 : -1);
            if (vm.Selection is { } choisi) Grille.ScrollIntoView(choisi);
            e.Handled = true;
        };
        // Dans la liste, Entrée choisit l'article (sans ouvrir la fiche) ; Ctrl+O ou un double-clic ouvre la fiche.
        Grille.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Return || DataContext is not ArticlesViewModel vm) return;
            if (Keyboard.Modifiers == ModifierKeys.Control) vm.VendreCommand.Execute(null);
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

/// <summary>
/// Vente au comptoir : le curseur revient toujours dans la recherche d'articles ; F4 → client, ↑ ↓ → choisir dans les
/// résultats (ou ↓ → lignes), un clic choisit, Entrée → quantité → prix → ajout, Suppr dans les lignes → retire, F9 encaisse dans le mode de paiement
/// choisi sous les lignes (sans fenêtre).
/// </summary>
public partial class VenteComptoirView : UserControl
{
    private VenteComptoirViewModel? _vm;

    public VenteComptoirView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm is not null)
            {
                _vm.FocusRecherche -= FocusRecherche;
                _vm.FocusQuantite -= FocusQuantite;
                _vm.FocusPrix -= FocusPrix;
                _vm.FocusCorrectionStock -= FocusCorrection;
            }
            _vm = DataContext as VenteComptoirViewModel;
            // Le prix d'achat de chaque ligne, avant le prix de vente : seulement pour qui a le droit de voir les achats.
            ColonnePrixAchat.Visibility = _vm?.PeutVoirAchats == true ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            if (_vm is not null)
            {
                _vm.FocusRecherche += FocusRecherche;
                _vm.FocusQuantite += FocusQuantite;
                _vm.FocusPrix += FocusPrix;
                _vm.FocusCorrectionStock += FocusCorrection;
            }
        };
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true) FocusRecherche(this, EventArgs.Empty);
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F4) return;
            ChampClient.Focus();
            _vm?.SelecteurClient.MontrerTousCommand.Execute(null); // F4 : la liste des clients s'ouvre tout de suite
            e.Handled = true; // sinon F4 ouvrirait l'écran Clients
        };
        // Les résultats ouverts : ↑ ↓ changent l'article choisi sans quitter la case (Entrée l'ajoute) ; sinon ↓ → les lignes.
        ChampArticle.PreviewKeyDown += (_, e) =>
        {
            if (_vm is null || e.Key is not (Key.Down or Key.Up)) return;
            if (_vm.ResultatsVisibles)
            {
                _vm.ChoisirResultat(e.Key == Key.Down ? 1 : -1);
                if (_vm.ResultatSelection is { } choisi) GrilleResultats.ScrollIntoView(choisi);
            }
            else if (e.Key == Key.Down) GrilleLignes.Focus();
            else return;
            e.Handled = true;
        };
        GrilleResultats.PreviewKeyDown += (_, e) =>
        {
            if (_vm is null) return;
            if (e.Key == Key.Return) _vm.DemanderQuantite();
            else if (e.Key == Key.Escape) _vm.FermerResultatsCommand.Execute(null);
            else return;
            e.Handled = true;
        };
        GrilleLignes.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Delete || e.OriginalSource is TextBox || _vm is null) return;
            _vm.RetirerLigneCommand.Execute(null);
            e.Handled = true;
        };
    }

    private void FocusRecherche(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => ChampArticle.Focus(), System.Windows.Threading.DispatcherPriority.Input);

    private void FocusQuantite(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            ChampQuantite.Focus();
            ChampQuantite.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);

    private void FocusPrix(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            ChampPrix.Focus();
            ChampPrix.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);

    private void FocusCorrection(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            ChampCorrectionStock.Focus();
            ChampCorrectionStock.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
}

public partial class DocumentsView : UserControl
{
    public DocumentsView() => InitializeComponent();
}

public partial class ReglementsView : UserControl
{
    public ReglementsView() => InitializeComponent();
}

public partial class CaisseView : UserControl
{
    public CaisseView() => InitializeComponent();
}

public partial class DepensesView : UserControl
{
    public DepensesView() => InitializeComponent();
}

public partial class ConsignesView : UserControl
{
    public ConsignesView() => InitializeComponent();
}

public partial class AchatsView : UserControl
{
    public AchatsView() => InitializeComponent();
}

public partial class ReglementsFournisseursView : UserControl
{
    public ReglementsFournisseursView() => InitializeComponent();
}

public partial class ReapprovisionnementView : UserControl
{
    public ReapprovisionnementView() => InitializeComponent();
}

/// <summary>Saisie d'un achat : curseur dans la recherche d'article, flèche bas → résultats, curseur rendu après chaque ajout.</summary>
public partial class AchatEditeurView : UserControl
{
    private AchatEditeurViewModel? _vm;

    public AchatEditeurView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true) Dispatcher.BeginInvoke(() => ChampArticle.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        };
        ChampArticle.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Down || _vm is not { ResultatsVisibles: true }) return;
            GrilleResultats.Focus();
            e.Handled = true;
        };
        // Entrée ou double-clic sur un article trouvé : on passe à sa quantité (rien n'est ajouté sans elle).
        GrilleResultats.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Return || _vm is null) return;
            _vm.DemanderQuantite();
            e.Handled = true;
        };
        GrilleResultats.MouseDoubleClick += (_, _) => _vm?.DemanderQuantite();
        DataContextChanged += (_, _) =>
        {
            if (_vm is not null)
            {
                _vm.FocusRecherche -= Focaliser;
                _vm.FocusQuantite -= FocaliserQuantite;
                _vm.FocusPrix -= FocaliserPrix;
                _vm.PropertyChanged -= Vm_PropertyChanged;
            }
            _vm = DataContext as AchatEditeurViewModel;
            if (_vm is not null)
            {
                _vm.FocusRecherche += Focaliser;
                _vm.FocusQuantite += FocaliserQuantite;
                _vm.FocusPrix += FocaliserPrix;
                _vm.PropertyChanged += Vm_PropertyChanged;
            }
        };
    }

    private void FocaliserQuantite(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        ChampQuantite.Focus();
        ChampQuantite.SelectAll();
    }, System.Windows.Threading.DispatcherPriority.Input);

    // Sans le droit de voir les prix d'achat, Entrée dans la quantité ajoute directement la ligne.
    private void FocaliserPrix(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        if (_vm is { PeutVoirPrix: false })
        {
            _vm.AjouterResultatCommand.Execute(null);
            return;
        }
        ChampPrix.Focus();
        ChampPrix.SelectAll();
    }, System.Windows.Threading.DispatcherPriority.Input);

    private void Vm_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AchatEditeurViewModel.NouvelArticleOuvert) && _vm?.NouvelArticleOuvert == true)
            Dispatcher.BeginInvoke(() => ChampNouvelleDesignation.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void Focaliser(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() => ChampArticle.Focus(), System.Windows.Threading.DispatcherPriority.Input);
}

/// <summary>Rapports : la grille prend les colonnes du rapport affiché ; la liste des rapports est groupée.</summary>
public partial class RapportsView : UserControl
{
    private RapportsViewModel? _vm;

    public RapportsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm is not null) _vm.ColonnesChangees -= Reconstruire;
            _vm = DataContext as RapportsViewModel;
            if (_vm is null) return;
            _vm.ColonnesChangees += Reconstruire;
            var vue = System.Windows.Data.CollectionViewSource.GetDefaultView(_vm.Catalogue);
            vue.GroupDescriptions.Clear();
            vue.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(nameof(TruckParts.Services.Rapports.RapportInfo.Groupe)));
            ListeRapports.ItemsSource = vue;
            Reconstruire(this, EventArgs.Empty);
        };
    }

    private void Reconstruire(object? sender, EventArgs e)
    {
        Grille.Columns.Clear();
        if (_vm?.Resultat is not { } r) return;
        for (var i = 0; i < r.Colonnes.Count; i++)
        {
            var c = r.Colonnes[i];
            var droite = c.Format is not (TruckParts.Services.Rapports.FormatValeur.Texte or TruckParts.Services.Rapports.FormatValeur.Date);
            var style = new System.Windows.Style(typeof(TextBlock));
            if (droite) style.Setters.Add(new System.Windows.Setter(TextBlock.TextAlignmentProperty, System.Windows.TextAlignment.Right));
            Grille.Columns.Add(new DataGridTextColumn
            {
                Header = c.Titre,
                Binding = new System.Windows.Data.Binding($"Valeurs[{i}]"),
                Width = new DataGridLength(c.Largeur, DataGridLengthUnitType.Star),
                ElementStyle = style,
            });
        }
    }
}

/// <summary>Inventaire au scanner : code → Entrée → quantité → Entrée → retour au code.</summary>
public partial class InventairesView : UserControl
{
    private InventairesViewModel? _vm;

    public InventairesView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm is not null) _vm.Focus -= Focaliser;
            _vm = DataContext as InventairesViewModel;
            if (_vm is not null) _vm.Focus += Focaliser;
        };
    }

    private void Focaliser(object? sender, bool quantite) => Dispatcher.BeginInvoke(() =>
    {
        var champ = quantite ? ChampQuantite : ChampCode;
        champ.Focus();
        champ.SelectAll();
    }, System.Windows.Threading.DispatcherPriority.Input);
}

public partial class RangementView : UserControl
{
    public RangementView() => InitializeComponent();
}

public partial class GarantiesView : UserControl
{
    public GarantiesView() => InitializeComponent();
}

public partial class RelancesView : UserControl
{
    public RelancesView() => InitializeComponent();
}

public partial class TransfertsView : UserControl
{
    public TransfertsView() => InitializeComponent();
}

public partial class PosteView : UserControl
{
    public PosteView() => InitializeComponent();
}

public partial class MiseEnServiceView : UserControl
{
    public MiseEnServiceView() => InitializeComponent();
}

public partial class CataloguesFournisseursView : UserControl
{
    public CataloguesFournisseursView() => InitializeComponent();
}
