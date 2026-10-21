using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TruckParts.App.ViewModels;

namespace TruckParts.App.Views;

public partial class FenetrePrincipale : Window
{
    private readonly ShellViewModel _vm;
    private IInputElement? _focusAvantPalette;

    public FenetrePrincipale(ShellViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (vm.Palette.Ouverte) vm.Palette.Fermer();
                else vm.Palette.Ouvrir();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && vm.Palette.Ouverte)
            {
                vm.Palette.Fermer();
                e.Handled = true;
            }
        };
        vm.Palette.PropertyChanged += Palette_PropertyChanged;
        Closed += (_, _) => vm.Palette.PropertyChanged -= Palette_PropertyChanged;
    }

    private void Palette_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PaletteViewModel.Ouverte))
        {
            if (_vm.Palette.Ouverte)
            {
                _focusAvantPalette = Keyboard.FocusedElement;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    ChampPalette.Focus();
                    ChampPalette.CaretIndex = ChampPalette.Text.Length;
                });
            }
            else if (_focusAvantPalette is UIElement { IsVisible: true } precedent) precedent.Focus();
        }
        else if (e.PropertyName == nameof(PaletteViewModel.Selection) && _vm.Palette.Selection is { } choisie)
            ListePalette.ScrollIntoView(choisie);
    }

    private void ChampPalette_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                _vm.Palette.Deplacer(1);
                e.Handled = true;
                break;
            case Key.Up:
                _vm.Palette.Deplacer(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                _vm.Palette.Executer(null, Keyboard.Modifiers == ModifierKeys.Control);
                e.Handled = true;
                break;
        }
    }

    private void ListePalette_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // Un clic sur une ligne l'exécute (Ctrl+clic : ajouter la pièce à la vente).
        if (ItemsControl.ContainerFromElement(ListePalette, (DependencyObject)e.OriginalSource) is ListBoxItem { DataContext: EntreePalette entree })
            _vm.Palette.Executer(entree, Keyboard.Modifiers == ModifierKeys.Control);
    }

    private void FondPalette_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => _vm.Palette.Fermer();

    private void EntreeMenuUtilisateur_Click(object sender, RoutedEventArgs e) => BoutonUtilisateur.IsChecked = false;

    private void MenuUtilisateur_Closed(object? sender, EventArgs e) => BoutonUtilisateur.IsChecked = false;

    /// <summary>Changement d'onglet : l'écran apparaît en fondu, sans à-coup.</summary>
    private void Onglets_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, OngletsOuverts)) return;
        if (OngletsOuverts.Template?.FindName("Contenu", OngletsOuverts) is not UIElement contenu) return;
        contenu.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
        if (contenu.RenderTransform is not TranslateTransform glisse)
            contenu.RenderTransform = glisse = new TranslateTransform();
        glisse.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }
}
