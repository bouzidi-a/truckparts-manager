using System.Windows;
using TruckParts.App.ViewModels;

namespace TruckParts.App.Views;

public partial class PremierDemarrageWindow : Window
{
    public PremierDemarrageWindow(PremierDemarrageViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        ChampMotDePasse.PasswordChanged += (_, _) => vm.MotDePasse = ChampMotDePasse.Password;
        ChampConfirmation.PasswordChanged += (_, _) => vm.Confirmation = ChampConfirmation.Password;
        vm.Terminee += (_, _) => DialogResult = true;
    }

    private void ReglerBase_Click(object sender, RoutedEventArgs e) => App.ReglerBaseDonnees(this);
}
