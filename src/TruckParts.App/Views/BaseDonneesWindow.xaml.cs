using System.Windows;
using TruckParts.App.ViewModels;

namespace TruckParts.App.Views;

public partial class BaseDonneesWindow : Window
{
    public BaseDonneesWindow(BaseDonneesViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        ChampMotDePasse.Password = vm.MotDePasse;
        ChampMotDePasse.PasswordChanged += (_, _) => vm.MotDePasse = ChampMotDePasse.Password;
        vm.Terminee += (_, _) => Close();
    }
}
