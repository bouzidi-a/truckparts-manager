using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using TruckParts.App.Infrastructure;

namespace TruckParts.App.Views;

/// <summary>Choix d'une couleur : pastilles des couleurs courantes, code (#185FA5) et « aucune ».</summary>
public sealed class SelecteurCouleur : UserControl
{
    public static readonly DependencyProperty CouleurProperty = DependencyProperty.Register(
        nameof(Couleur), typeof(string), typeof(SelecteurCouleur),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((SelecteurCouleur)d).Marquer()));

    public static readonly DependencyProperty AucunePermiseProperty = DependencyProperty.Register(
        nameof(AucunePermise), typeof(bool), typeof(SelecteurCouleur), new PropertyMetadata(true, (d, e) => ((SelecteurCouleur)d)._aucune.Visibility = e.NewValue is true ? Visibility.Visible : Visibility.Collapsed));

    public static IReadOnlyList<string> Palette { get; } =
        ["#1C1F24", "#5F6670", "#B8BEC6", "#FFFFFF", "#185FA5", "#0C447C", "#E6F1FB", "#3B6D11", "#A32D2D", "#854F0B", "#5A2D82", "#F3F5F8"];

    private readonly List<Button> _pastilles = [];
    private readonly Button _aucune;

    public string? Couleur
    {
        get => (string?)GetValue(CouleurProperty);
        set => SetValue(CouleurProperty, value);
    }

    public bool AucunePermise
    {
        get => (bool)GetValue(AucunePermiseProperty);
        set => SetValue(AucunePermiseProperty, value);
    }

    public SelecteurCouleur()
    {
        var pastilles = new WrapPanel();
        foreach (var couleur in Palette)
        {
            var b = new Button
            {
                Width = 20, Height = 20, MinHeight = 0, Padding = new Thickness(0), Margin = new Thickness(0, 0, 3, 3), ToolTip = couleur,
                Background = RenduModele.Brosse(couleur), BorderThickness = new Thickness(1), Tag = couleur,
            };
            b.Click += (_, _) => Couleur = couleur;
            _pastilles.Add(b);
            pastilles.Children.Add(b);
        }
        _aucune = new Button { Content = "Aucune", MinHeight = 0, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 3, 3), FontSize = 11 };
        _aucune.Click += (_, _) => Couleur = null;
        pastilles.Children.Add(_aucune);

        var code = new TextBox { Width = 82, MinHeight = 24, VerticalAlignment = VerticalAlignment.Top, Padding = new Thickness(4, 2, 4, 2), FontSize = 12, ToolTip = "Code couleur, ex. #185FA5" };
        code.SetBinding(TextBox.TextProperty, new Binding(nameof(Couleur)) { Source = this, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus, TargetNullValue = "" });
        code.LostFocus += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(code.Text)) Couleur = null;
        };
        var panneau = new DockPanel();
        DockPanel.SetDock(code, Dock.Right);
        panneau.Children.Add(code);
        panneau.Children.Add(pastilles);
        Content = panneau;
    }

    private void Marquer()
    {
        foreach (var b in _pastilles)
        {
            var choisie = string.Equals(b.Tag as string, Couleur, StringComparison.OrdinalIgnoreCase);
            b.BorderThickness = new Thickness(choisie ? 2.5 : 1);
            b.BorderBrush = choisie ? Brushes.DodgerBlue : (Brush)(TryFindResource("B.BordureForte") ?? Brushes.Gray);
        }
    }
}
