using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Propriétés attachées des styles (docs/18-design.md) : texte d'aide dans une case vide, icône au début d'une case,
/// texte d'un tableau sans ligne. Les textes écrits dans les vues sont traduits comme les autres (Traduction).
/// </summary>
public static class Interface
{
    /// <summary>Texte grisé affiché tant que la case est vide (ex. « Code, référence OE, code-barres… »).</summary>
    public static readonly DependencyProperty IndiceProperty = DependencyProperty.RegisterAttached(
        "Indice", typeof(string), typeof(Interface), new FrameworkPropertyMetadata(null));

    public static void SetIndice(DependencyObject element, string? valeur) => element.SetValue(IndiceProperty, valeur);
    public static string? GetIndice(DependencyObject element) => (string?)element.GetValue(IndiceProperty);

    /// <summary>Icône (Segoe Fluent Icons) affichée au début de la case, ex. la loupe d'une recherche.</summary>
    public static readonly DependencyProperty IconeProperty = DependencyProperty.RegisterAttached(
        "Icone", typeof(string), typeof(Interface), new FrameworkPropertyMetadata(null));

    public static void SetIcone(DependencyObject element, string? valeur) => element.SetValue(IconeProperty, valeur);
    public static string? GetIcone(DependencyObject element) => (string?)element.GetValue(IconeProperty);

    public const string TexteVideParDefaut = "Rien à afficher pour l'instant";

    /// <summary>Texte affiché au milieu d'un tableau sans ligne ; vide pour ne rien afficher.</summary>
    public static readonly DependencyProperty TexteVideProperty = DependencyProperty.RegisterAttached(
        "TexteVide", typeof(string), typeof(Interface), new FrameworkPropertyMetadata(TexteVideParDefaut));

    public static void SetTexteVide(DependencyObject element, string? valeur) => element.SetValue(TexteVideProperty, valeur);
    public static string? GetTexteVide(DependencyObject element) => (string?)element.GetValue(TexteVideProperty);
}

/// <summary>Vrai si toutes les valeurs sont égales (ex. le module du menu et l'onglet ouvert).</summary>
public sealed class Egalite : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length > 1 && values.Skip(1).All(v => Equals(v, values[0]));

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
