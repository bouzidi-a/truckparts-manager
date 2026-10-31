using System.Windows;
using TruckParts.App.ViewModels;

namespace TruckParts.App.Views;

public partial class ActivationWindow : Window
{
    public ActivationWindow(ActivationViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.Terminee += (_, _) => DialogResult = true;
    }

    private void Quitter_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
