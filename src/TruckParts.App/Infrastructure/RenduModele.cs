using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Etiquettes;
using TruckParts.Services.Impression;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Dessine les pages composées par <see cref="MiseEnPage"/> en WPF : la même page pour l'éditeur, l'aperçu et l'imprimante
/// (docs/11 §1 « ce que vous voyez est ce qui s'imprime »). Unités : 1 mm = 96 / 25,4 pixels WPF.
/// </summary>
public static class RenduModele
{
    public const double Mm = 96 / 25.4;
    public static readonly Size A4 = new(ModeleContenu.LargeurA4 * Mm, ModeleContenu.HauteurA4 * Mm);

    /// <summary>Une page A4 dessinée sur un Canvas (fond blanc), avec éventuellement le décalage de calibrage de l'imprimante.</summary>
    public static Canvas Page(PageComposee page, Func<string, string?> cheminImage, CalibrationImprimante? calibration = null)
    {
        var canvas = new Canvas { Width = A4.Width, Height = A4.Height, Background = Brushes.White, ClipToBounds = true, FlowDirection = FlowDirection.LeftToRight };
        Traduction.SetIgnorer(canvas, true);
        TextOptions.SetTextFormattingMode(canvas, TextFormattingMode.Ideal);
        var contenu = canvas;
        if (calibration is { } c && (c.DecalageX != 0 || c.DecalageY != 0))
        {
            // Tout le dessin glisse ; la feuille reste à sa place.
            contenu = new Canvas { Width = A4.Width, Height = A4.Height, RenderTransform = new TranslateTransform(c.DecalageX * Mm, c.DecalageY * Mm) };
            canvas.Children.Add(contenu);
        }

        if (page.FondDePage is { } fond && Bitmap(cheminImage(fond)) is { } imageFond)
            contenu.Children.Add(new Image { Source = imageFond, Width = A4.Width, Height = A4.Height, Stretch = Stretch.Fill, Opacity = Math.Clamp(page.OpaciteFond, 0, 1) });

        foreach (var forme in page.Formes)
            if (Dessiner(forme, cheminImage) is { } element) contenu.Children.Add(element);

        foreach (var texte in page.Filigranes) contenu.Children.Add(Filigrane(texte, page));
        return canvas;
    }

    /// <summary>Filigrane en diagonale au centre de la page.</summary>
    private static UIElement Filigrane(string texte, PageComposee page)
    {
        var bloc = new TextBlock
        {
            Text = texte, FontSize = Math.Clamp(page.TailleFiligrane, 20, 200) * 96 / 72, FontWeight = FontWeights.Bold,
            Foreground = Brosse(page.CouleurFiligrane) ?? Brushes.Black, Opacity = Math.Clamp(page.OpaciteFiligrane, 0, 1),
            Width = A4.Height, TextAlignment = TextAlignment.Center, IsHitTestVisible = false,
        };
        bloc.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(bloc, (A4.Width - A4.Height) / 2);
        Canvas.SetTop(bloc, (A4.Height - bloc.DesiredSize.Height) / 2);
        bloc.RenderTransformOrigin = new Point(0.5, 0.5);
        bloc.RenderTransform = new RotateTransform(-55);
        return bloc;
    }

    public static FrameworkElement? Dessiner(Forme forme, Func<string, string?> cheminImage) => forme switch
    {
        FormeTexte t => Texte(t),
        FormeRectangle r => Rectangle(r),
        FormeTrait l => new Line
        {
            X1 = l.X1 * Mm, Y1 = l.Y1 * Mm, X2 = l.X2 * Mm, Y2 = l.Y2 * Mm, Stroke = Brosse(l.Couleur) ?? Brushes.Black,
            StrokeThickness = Math.Max(l.Epaisseur * Mm, 0.5), SnapsToDevicePixels = true,
        },
        FormeImage i => Image(i, cheminImage),
        FormeCode c => Code(c),
        _ => null,
    };

    private static FrameworkElement Texte(FormeTexte t)
    {
        var s = t.Style;
        var bloc = new TextBlock
        {
            Text = t.Texte,
            FontFamily = new FontFamily(s.Police),
            FontSize = Math.Max(s.Taille, 1) * 96 / 72,
            FontWeight = s.Gras ? FontWeights.Bold : FontWeights.Normal,
            FontStyle = s.Italique ? FontStyles.Italic : FontStyles.Normal,
            Foreground = Brosse(s.Couleur) ?? Brushes.Black,
            TextAlignment = s.Alignement switch
            {
                AlignementTexte.Centre => TextAlignment.Center,
                AlignementTexte.Droite => TextAlignment.Right,
                AlignementTexte.Justifie => TextAlignment.Justify,
                _ => TextAlignment.Left,
            },
            TextWrapping = s.UneSeuleLigne ? TextWrapping.NoWrap : TextWrapping.Wrap,
            TextTrimming = s.UneSeuleLigne ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            FlowDirection = s.DroiteAGauche ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            VerticalAlignment = s.Vertical switch
            {
                AlignementVertical.Milieu => VerticalAlignment.Center,
                AlignementVertical.Bas => VerticalAlignment.Bottom,
                _ => VerticalAlignment.Top,
            },
            LineHeight = Math.Max(s.Taille, 1) * 96 / 72 * 1.22,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };
        if (s.Souligne) bloc.TextDecorations = TextDecorations.Underline;
        var vertical = t.Rotation == 90;
        var cadre = new Grid
        {
            Width = (vertical ? t.Zone.Hauteur : t.Zone.Largeur) * Mm,
            Height = (vertical ? t.Zone.Largeur : t.Zone.Hauteur) * Mm,
            ClipToBounds = true,
        };
        if (s.Ajuster)
        {
            // Réduit le texte (jamais agrandi) pour qu'il tienne sur une ligne dans son cadre.
            bloc.TextWrapping = TextWrapping.NoWrap;
            bloc.TextTrimming = TextTrimming.None;
            cadre.Children.Add(new Viewbox
            {
                Child = bloc, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = bloc.TextAlignment switch { TextAlignment.Center => HorizontalAlignment.Center, TextAlignment.Right => HorizontalAlignment.Right, _ => HorizontalAlignment.Left },
                VerticalAlignment = bloc.VerticalAlignment,
            });
        }
        else cadre.Children.Add(bloc);
        // Texte vertical : écrit de bas en haut, en tournant autour du coin bas-gauche de sa zone.
        Canvas.SetLeft(cadre, t.Zone.X * Mm);
        Canvas.SetTop(cadre, (vertical ? t.Zone.Bas : t.Zone.Y) * Mm);
        if (vertical) cadre.RenderTransform = new RotateTransform(-90);
        return cadre;
    }

    private static FrameworkElement Rectangle(FormeRectangle r)
    {
        FrameworkElement element;
        var bordure = r.Bordure is null || r.Epaisseur <= 0 ? null : Brosse(r.Bordure);
        if (r.Ellipse)
            element = new Ellipse { Fill = Brosse(r.Fond), Stroke = bordure, StrokeThickness = bordure is null ? 0 : Math.Max(r.Epaisseur * Mm, 0.5) };
        else
            element = new Border
            {
                Background = Brosse(r.Fond), BorderBrush = bordure,
                BorderThickness = new Thickness(bordure is null ? 0 : Math.Max(r.Epaisseur * Mm, 0.5)),
                CornerRadius = new CornerRadius(Math.Max(r.Rayon, 0) * Mm), SnapsToDevicePixels = true,
            };
        element.Width = r.Zone.Largeur * Mm;
        element.Height = r.Zone.Hauteur * Mm;
        element.Opacity = Math.Clamp(r.Opacite, 0, 1);
        Canvas.SetLeft(element, r.Zone.X * Mm);
        Canvas.SetTop(element, r.Zone.Y * Mm);
        return element;
    }

    private static FrameworkElement? Image(FormeImage i, Func<string, string?> cheminImage)
    {
        var source = Bitmap(cheminImage(i.Fichier));
        if (source is null) return null;
        var image = new Image
        {
            Source = source, Width = i.Zone.Largeur * Mm, Height = i.Zone.Hauteur * Mm, Opacity = Math.Clamp(i.Opacite, 0, 1),
            Stretch = i.ConserverProportions ? Stretch.Uniform : Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left,
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        Canvas.SetLeft(image, i.Zone.X * Mm);
        Canvas.SetTop(image, i.Zone.Y * Mm);
        return image;
    }

    private static FrameworkElement? Code(FormeCode c)
    {
        var groupe = new GeometryGroup();
        double largeurModules, hauteurModules;
        try
        {
            if (c.Qr)
            {
                var modules = CodesBarres.EncoderQr(c.Valeur);
                largeurModules = modules.GetLength(0);
                hauteurModules = modules.GetLength(1);
                for (var x = 0; x < largeurModules; x++)
                    for (var y = 0; y < hauteurModules; y++)
                        if (modules[x, y]) groupe.Children.Add(new RectangleGeometry(new Rect(x, y, 1, 1)));
            }
            else
            {
                var code = CodesBarres.Encoder(c.Valeur);
                largeurModules = code.Modules.Length;
                hauteurModules = 1;
                for (var i = 0; i < code.Modules.Length;)
                {
                    if (!code.Modules[i]) { i++; continue; }
                    var debut = i;
                    while (i < code.Modules.Length && code.Modules[i]) i++;
                    groupe.Children.Add(new RectangleGeometry(new Rect(debut, 0, i - debut, 1)));
                }
            }
        }
        catch (ArgumentException)
        {
            return null;
        }
        var dessin = new DrawingGroup();
        dessin.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, largeurModules, hauteurModules))));
        dessin.Children.Add(new GeometryDrawing(Brosse(c.Couleur) ?? Brushes.Black, null, groupe));
        dessin.Freeze();
        var image = new Image
        {
            Source = new DrawingImage(dessin), Width = c.Zone.Largeur * Mm, Height = c.Zone.Hauteur * Mm,
            Stretch = c.Qr ? Stretch.Uniform : Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left,
        };
        RenderOptions.SetEdgeMode(image, EdgeMode.Aliased);
        Canvas.SetLeft(image, c.Zone.X * Mm);
        Canvas.SetTop(image, c.Zone.Y * Mm);
        return image;
    }

    // ---------- Document, aperçu, impression ----------

    public static FixedDocument Document(IReadOnlyList<PageComposee> pages, Func<string, string?> cheminImage, CalibrationImprimante? calibration = null)
    {
        var document = new FixedDocument();
        document.DocumentPaginator.PageSize = A4;
        foreach (var p in pages)
        {
            var canvas = Page(p, cheminImage, calibration);
            var page = new FixedPage { Width = A4.Width, Height = A4.Height, Background = Brushes.White };
            page.Children.Add(canvas);
            var contenu = new PageContent();
            ((System.Windows.Markup.IAddChild)contenu).AddChild(page);
            document.Pages.Add(contenu);
        }
        return document;
    }

    /// <summary>Envoie le document à l'imprimante (choisie, ou celle par défaut). Avec <paramref name="demander"/>, montre la boîte d'impression.</summary>
    public static bool Imprimer(FixedDocument document, string titre, string? imprimante, bool demander)
    {
        var dialogue = new PrintDialog();
        if (!string.IsNullOrWhiteSpace(imprimante))
        {
            try
            {
                dialogue.PrintQueue = new LocalPrintServer().GetPrintQueue(imprimante);
            }
            catch (PrintQueueException)
            {
                // Imprimante absente : on garde celle par défaut.
            }
        }
        if (demander && dialogue.ShowDialog() != true) return false;
        dialogue.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4);
        dialogue.PrintTicket.PageOrientation = PageOrientation.Portrait;
        dialogue.PrintDocument(document.DocumentPaginator, titre);
        return true;
    }

    /// <summary>L'imprimante PDF de Windows, si elle est installée.</summary>
    public static string? ImprimantePdf() =>
        ImpressionDocuments.Imprimantes().FirstOrDefault(n => n.Contains("PDF", StringComparison.OrdinalIgnoreCase));

    // ---------- Outils ----------

    private static readonly Dictionary<string, (DateTime Date, BitmapSource Image)> Images = new(StringComparer.OrdinalIgnoreCase);

    public static BitmapSource? Bitmap(string? chemin)
    {
        if (string.IsNullOrWhiteSpace(chemin) || !File.Exists(chemin)) return null;
        var date = File.GetLastWriteTimeUtc(chemin);
        lock (Images)
        {
            if (Images.TryGetValue(chemin, out var deja) && deja.Date == date) return deja.Image;
        }
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.UriSource = new Uri(chemin);
            image.EndInit();
            image.Freeze();
            lock (Images) Images[chemin] = (date, image);
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Taille en pixels d'une image (pour l'avertissement « logo flou »).</summary>
    public static (int Largeur, int Hauteur)? TaillePixels(string? chemin) => Bitmap(chemin) is { } b ? (b.PixelWidth, b.PixelHeight) : null;

    public static SolidColorBrush? Brosse(string? couleur)
    {
        if (string.IsNullOrWhiteSpace(couleur)) return null;
        try
        {
            var brosse = new SolidColorBrush((Color)ColorConverter.ConvertFromString(couleur.Trim()));
            brosse.Freeze();
            return brosse;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
