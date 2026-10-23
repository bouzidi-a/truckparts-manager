using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace TruckParts.App.Infrastructure;

/// <summary>Vrai → Visible. Avec Inverse=True : vrai → Collapsed.</summary>
public sealed class BooleenVersVisibilite : IValueConverter
{
    public bool Inverse { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        (value is true) ^ Inverse ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        (value is Visibility.Visible) ^ Inverse;
}

/// <summary>Null ou texte vide → Collapsed. Avec Inverse=True : visible seulement si vide.</summary>
public sealed class VideVersMasque : IValueConverter
{
    public bool Inverse { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var vide = value is null || value is string s && string.IsNullOrWhiteSpace(s);
        return vide ^ Inverse ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class Inverseur : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

/// <summary>Chemin d'image → image chargée en mémoire (le fichier n'est pas verrouillé).</summary>
public sealed class CheminVersImage : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string chemin || !File.Exists(chemin)) return null;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        image.UriSource = new Uri(chemin);
        image.EndInit();
        image.Freeze();
        return image;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Date UTC → date locale « jj/mm/aaaa hh:mm ».</summary>
public sealed class DateUtcVersLocale : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        DateTime d => Formater(d),
        _ => "—",
    };

    public static string Formater(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.GetCultureInfo("fr-FR"));

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Taille en octets → « 245 Ko », « 1,2 Mo ».</summary>
public sealed class TailleFichier : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var octets = value is long l ? l : 0;
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        return octets switch
        {
            < 1024 => $"{octets} o",
            < 1024 * 1024 => $"{(octets / 1024d).ToString("0", fr)} Ko",
            _ => $"{(octets / 1024d / 1024d).ToString("0.0", fr)} Mo",
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Nombre ↔ texte français avec espaces simples : « 2 400,50 » (montants, paramètre « 2 ») ou « 12,5 » (quantités, « 3 »).
/// À la saisie, accepte aussi « 2400.5 », « 2.400,50 » ou « 2 400 DA ». Un champ vide donne null (ou 0 si non nullable).
/// </summary>
public sealed class NombreFrancais : IValueConverter
{
    // Espace insécable entre les milliers (« 4 200,00 ») : l'écran arabe (de droite à gauche) garde le nombre d'un seul tenant.
    private static readonly NumberFormatInfo Format = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "\u00A0" };

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not decimal d) return "";
        return Ecrire(d, parameter as string == "2");
    }

    /// <summary>« 4 200,00 » (deux décimales) ou « 12,5 ».</summary>
    public static string Ecrire(decimal d, bool deuxDecimales = false) => d.ToString(deuxDecimales ? "#,0.00" : "#,0.###", Format);

    public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var texte = value as string;
        if (string.IsNullOrWhiteSpace(texte))
            return Nullable.GetUnderlyingType(targetType) is not null ? null : 0m;
        return TruckParts.Services.Catalogue.ImportArticlesService.LireNombre(texte) is { } d ? d : DependencyProperty.UnsetValue;
    }
}

/// <summary>
/// Millimètres, points, opacité… (double) ↔ texte : « 12,5 » ou « 12.5 » acceptés. Vide → null pour un double? (ex. haut du
/// tableau sur les pages suivantes), sinon la saisie est refusée.
/// </summary>
public sealed class NombreDecimal : IValueConverter
{
    private static readonly NumberFormatInfo Format = new() { NumberDecimalSeparator = "," };

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        double d => d.ToString("0.##", Format),
        int i => i.ToString(CultureInfo.InvariantCulture),
        _ => "",
    };

    public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var texte = (value as string)?.Trim().Replace(" ", "").Replace(',', '.');
        var nullable = Nullable.GetUnderlyingType(targetType) is not null;
        if (string.IsNullOrEmpty(texte)) return nullable ? null : DependencyProperty.UnsetValue;
        if (texte is "-" or "." or "-.") return DependencyProperty.UnsetValue;
        var entier = (Nullable.GetUnderlyingType(targetType) ?? targetType) == typeof(int);
        if (entier) return int.TryParse(texte, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : DependencyProperty.UnsetValue;
        return double.TryParse(texte, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : DependencyProperty.UnsetValue;
    }
}

/// <summary>Mode des emplacements : vrai → « détaillé (quantités par emplacement) », faux → « simple ».</summary>
public sealed class ModeEmplacements : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? "détaillé (quantités par emplacement)" : "simple (tout le stock à l'emplacement principal)";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
