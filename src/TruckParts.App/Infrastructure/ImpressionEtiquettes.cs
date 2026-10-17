using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TruckParts.Services.Etiquettes;

namespace TruckParts.App.Infrastructure;

/// <summary>Format d'impression : une étiquette par page (rouleau thermique) ou une planche A4.</summary>
public sealed record FormatEtiquette(
    string Nom, double LargeurMm, double HauteurMm, int Colonnes = 1, int Lignes = 1,
    double PageLargeurMm = 0, double PageHauteurMm = 0, double MargeGaucheMm = 0, double MargeHautMm = 0)
{
    public bool EstPlanche => Colonnes * Lignes > 1;
    public double LargeurPage => EstPlanche ? PageLargeurMm : LargeurMm;
    public double HauteurPage => EstPlanche ? PageHauteurMm : HauteurMm;
    public override string ToString() => Nom;

    public static FormatEtiquette ArticleRouleau { get; } = new("Rouleau thermique 50 × 25 mm", 50, 25);
    public static FormatEtiquette ArticlePlanche { get; } = new("Planche A4 : 3 × 8 étiquettes de 70 × 37 mm", 70, 37, 3, 8, 210, 297, 0, 0.5);
    public static FormatEtiquette RayonRouleau { get; } = new("Rouleau thermique 100 × 30 mm", 100, 30);
    public static FormatEtiquette RayonPlanche { get; } = new("Planche A4 : 2 × 9 étiquettes de 100 × 30 mm", 100, 30, 2, 9, 210, 297, 5, 13.5);
}

/// <summary>
/// Étiquettes articles et emplacements (docs/09 §8) mises en page dans un document WPF,
/// montrées en aperçu avec le bouton d'impression de Windows.
/// </summary>
public static class ImpressionEtiquettes
{
    private const double PointsParMm = 96 / 25.4;
    private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    public static void ApercuArticles(IReadOnlyList<EtiquetteArticle> etiquettes, FormatEtiquette format, bool avecPrix) =>
        Afficher(Construire(etiquettes.Select(e => (Func<double, double, UIElement>)((l, h) => Article(e, l, h, avecPrix))).ToList(), format),
            $"Étiquettes articles — {etiquettes.Count}");

    public static void ApercuEmplacements(IReadOnlyList<EtiquetteEmplacement> etiquettes, FormatEtiquette format) =>
        Afficher(Construire(etiquettes.Select(e => (Func<double, double, UIElement>)((l, h) => Emplacement(e, l, h))).ToList(), format),
            $"Étiquettes de rayon — {etiquettes.Count}");

    private static FixedDocument Construire(IReadOnlyList<Func<double, double, UIElement>> etiquettes, FormatEtiquette format)
    {
        var document = new FixedDocument();
        var largeurPage = format.LargeurPage * PointsParMm;
        var hauteurPage = format.HauteurPage * PointsParMm;
        document.DocumentPaginator.PageSize = new Size(largeurPage, hauteurPage);

        var largeur = format.LargeurMm * PointsParMm;
        var hauteur = format.HauteurMm * PointsParMm;
        var parPage = format.Colonnes * format.Lignes;
        for (var debut = 0; debut < etiquettes.Count; debut += parPage)
        {
            var page = new FixedPage { Width = largeurPage, Height = hauteurPage, Background = Brushes.White };
            for (var i = 0; i < parPage && debut + i < etiquettes.Count; i++)
            {
                var element = etiquettes[debut + i](largeur, hauteur);
                FixedPage.SetLeft(element, format.MargeGaucheMm * PointsParMm + i % format.Colonnes * largeur);
                FixedPage.SetTop(element, format.MargeHautMm * PointsParMm + i / format.Colonnes * hauteur);
                page.Children.Add(element);
            }
            var contenu = new PageContent();
            ((System.Windows.Markup.IAddChild)contenu).AddChild(page);
            document.Pages.Add(contenu);
        }
        return document;
    }

    private static UIElement Article(EtiquetteArticle e, double largeur, double hauteur, bool avecPrix)
    {
        var marge = 2 * PointsParMm;
        var grille = new Grid { Width = largeur, Height = hauteur, Margin = new Thickness(0) };
        var pile = new DockPanel { Margin = new Thickness(marge, marge * 0.75, marge, marge * 0.75), LastChildFill = true };

        var haut = new DockPanel();
        if (!string.IsNullOrEmpty(e.Emplacement))
        {
            var emplacement = Texte(e.Emplacement, 9, FontWeights.Bold);
            DockPanel.SetDock(emplacement, Dock.Right);
            haut.Children.Add(emplacement);
        }
        haut.Children.Add(Texte(e.Code, 9, FontWeights.Bold));
        DockPanel.SetDock(haut, Dock.Top);
        pile.Children.Add(haut);

        var designation = Texte(e.Designation, 7, FontWeights.Normal);
        DockPanel.SetDock(designation, Dock.Top);
        pile.Children.Add(designation);

        var bas = new DockPanel();
        if (!string.IsNullOrEmpty(e.RefOE)) bas.Children.Add(Texte($"OE {e.RefOE}", 6.5, FontWeights.Normal));
        if (avecPrix)
        {
            var prix = Texte($"{e.PrixDetail.ToString("#,0.00", Francais)} DA", 7.5, FontWeights.Bold);
            prix.HorizontalAlignment = HorizontalAlignment.Right;
            bas.Children.Add(prix);
        }
        DockPanel.SetDock(bas, Dock.Top);
        pile.Children.Add(bas);

        pile.Children.Add(CodeBarres(e.CodeBarres, Math.Max(hauteur * 0.32, 6 * PointsParMm)));
        grille.Children.Add(pile);
        return grille;
    }

    private static UIElement Emplacement(EtiquetteEmplacement e, double largeur, double hauteur)
    {
        var marge = 2 * PointsParMm;
        var grille = new Grid { Width = largeur, Height = hauteur };
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var code = new Viewbox
        {
            Stretch = Stretch.Uniform, Margin = new Thickness(marge),
            Child = new TextBlock { Text = e.Code, FontWeight = FontWeights.Bold, FontFamily = new FontFamily("Segoe UI"), Foreground = Brushes.Black },
        };
        grille.Children.Add(code);

        var droite = new DockPanel { Margin = new Thickness(marge) };
        var zone = Texte(e.Zone, 7, FontWeights.Normal);
        DockPanel.SetDock(zone, Dock.Bottom);
        droite.Children.Add(zone);
        droite.Children.Add(CodeBarres(e.CodeBarres, hauteur * 0.6));
        Grid.SetColumn(droite, 1);
        grille.Children.Add(droite);
        return grille;
    }

    private static TextBlock Texte(string texte, double taillePoints, FontWeight graisse) => new()
    {
        Text = texte,
        FontSize = taillePoints * 96 / 72,
        FontWeight = graisse,
        FontFamily = new FontFamily("Segoe UI"),
        Foreground = Brushes.Black,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    /// <summary>Barres noires dessinées en vectoriel (nettes à toutes les résolutions d'imprimante).</summary>
    private static UIElement CodeBarres(CodeBarresEncode code, double hauteur)
    {
        var groupe = new GeometryGroup();
        // Zone blanche de 10 modules de chaque côté, exigée par les lecteurs.
        const int zoneBlanche = 10;
        var total = code.Modules.Length + 2 * zoneBlanche;
        groupe.Children.Add(new RectangleGeometry(new Rect(0, 0, total, 1)));
        var dessin = new DrawingGroup();
        dessin.Children.Add(new GeometryDrawing(Brushes.White, null, groupe));

        var barres = new GeometryGroup();
        for (var i = 0; i < code.Modules.Length;)
        {
            if (!code.Modules[i]) { i++; continue; }
            var debut = i;
            while (i < code.Modules.Length && code.Modules[i]) i++;
            barres.Children.Add(new RectangleGeometry(new Rect(zoneBlanche + debut, 0, i - debut, 1)));
        }
        dessin.Children.Add(new GeometryDrawing(Brushes.Black, null, barres));
        dessin.Freeze();

        var image = new Image { Source = new DrawingImage(dessin), Stretch = Stretch.Fill, Height = hauteur, VerticalAlignment = VerticalAlignment.Bottom };
        RenderOptions.SetEdgeMode(image, EdgeMode.Aliased);
        return image;
    }

    private static void Afficher(FixedDocument document, string titre)
    {
        var fenetre = new Window
        {
            Title = $"{titre} — aperçu avant impression",
            Width = 900,
            Height = 760,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive),
            Content = new DocumentViewer { Document = document, FlowDirection = FlowDirection.LeftToRight },
        };
        fenetre.Show();
    }
}
