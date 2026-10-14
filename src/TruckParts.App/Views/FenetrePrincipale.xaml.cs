using System.Windows;
using System.Windows.Input;
using TruckParts.App.ViewModels;

namespace TruckParts.App.Views;

public partial class FenetrePrincipale : Window
{
    public FenetrePrincipale(ShellViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
            {
                ChampRecherche.Focus();
                ChampRecherche.SelectAll();
                e.Handled = true;
            }
        };
    }
}
