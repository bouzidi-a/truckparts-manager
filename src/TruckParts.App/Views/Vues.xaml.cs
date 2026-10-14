using System.Windows.Controls;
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
