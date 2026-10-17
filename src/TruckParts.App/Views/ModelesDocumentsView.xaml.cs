using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TruckParts.App.Infrastructure;
using TruckParts.App.ViewModels;
using TruckParts.Domain.Impression;

namespace TruckParts.App.Views;

/// <summary>
/// Éditeur de modèles : la page A4 dessinée par le moteur d'impression, et par-dessus un calque d'interaction
/// (cadres de sélection, poignées, glisser-déposer, flèches du clavier). Tout le reste passe par le ViewModel.
/// </summary>
public partial class ModelesDocumentsView : UserControl
{
    private const double Mm = RenduModele.Mm;
    private const double Poignee = 7;

    private ModelesDocumentsViewModel? _vm;

    // Glisser en cours : déplacement de la sélection, ou redimensionnement par une poignée.
    private Point? _depart;
    private string? _poignee;
    private List<(ElementModele Element, double X, double Y, double L, double H)> _origines = [];
    private bool _aBouge;

    public ModelesDocumentsView()
    {
        InitializeComponent();
        // La page A4 et ses règles restent de gauche à droite, même dans l'interface en arabe.
        Defilement.FlowDirection = FlowDirection.LeftToRight;
        Traduction.SetIgnorer(Defilement, true);
        DessinerRegles();
        DataContextChanged += (_, _) => Brancher();
        Interaction.MouseLeftButtonDown += SourisBas;
        Interaction.MouseMove += SourisDeplace;
        Interaction.MouseLeftButtonUp += SourisHaut;
        PreviewKeyDown += Clavier;
        ChoixImprimanteA4.SelectionChanged += (_, _) => _vm?.ImprimanteA4Changee();
        Feuille.Width = RenduModele.A4.Width;
        Feuille.Height = RenduModele.A4.Height;
    }

    private void Brancher()
    {
        if (_vm is not null)
        {
            _vm.PageRedessinee -= Redessiner;
            _vm.Selections.CollectionChanged -= SelectionsChangees;
            _vm.PropertyChanged -= ProprieteChangee;
        }
        _vm = DataContext as ModelesDocumentsViewModel;
        if (_vm is null) return;
        _vm.PageRedessinee += Redessiner;
        _vm.Selections.CollectionChanged += SelectionsChangees;
        _vm.PropertyChanged += ProprieteChangee;
        Redessiner(this, EventArgs.Empty);
    }

    private void SelectionsChangees(object? sender, NotifyCollectionChangedEventArgs e) => DessinerInteraction();

    private void ProprieteChangee(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ModelesDocumentsViewModel.Grille)) DessinerGuides();
    }

    // ---------- Dessin ----------

    private void Redessiner(object? sender, EventArgs e)
    {
        if (_vm?.PageCourante is { } page)
        {
            var canvas = RenduModele.Page(page, f => _vm.CheminImage(f));
            Rendu.Content = canvas;
        }
        else Rendu.Content = null;
        DessinerGuides();
        DessinerInteraction();
    }

    /// <summary>Marges en pointillé et grille légère tous les 5 mm.</summary>
    private void DessinerGuides()
    {
        Guides.Children.Clear();
        if (_vm?.Contenu is not { } contenu) return;
        if (_vm.Grille)
        {
            var grille = new GeometryGroup();
            for (var x = 5; x < 210; x += 5) grille.Children.Add(new LineGeometry(new Point(x * Mm, 0), new Point(x * Mm, RenduModele.A4.Height)));
            for (var y = 5; y < 297; y += 5) grille.Children.Add(new LineGeometry(new Point(0, y * Mm), new Point(RenduModele.A4.Width, y * Mm)));
            grille.Freeze();
            Guides.Children.Add(new Path { Data = grille, Stroke = new SolidColorBrush(Color.FromArgb(0x22, 0x18, 0x5F, 0xA5)), StrokeThickness = 0.5 });
        }
        var zone = TruckParts.Services.Impression.MiseEnPage.ZoneImprimable(contenu.Page);
        var marges = new Rectangle
        {
            Width = zone.Largeur * Mm, Height = zone.Hauteur * Mm, Stroke = new SolidColorBrush(Color.FromArgb(0x90, 0x85, 0x4F, 0x0B)),
            StrokeThickness = 0.8, StrokeDashArray = [4, 4],
        };
        Canvas.SetLeft(marges, zone.X * Mm);
        Canvas.SetTop(marges, zone.Y * Mm);
        Guides.Children.Add(marges);
    }

    /// <summary>Un cadre par élément de la page ; la sélection en couleur avec ses poignées.</summary>
    private void DessinerInteraction()
    {
        Interaction.Children.Clear();
        if (_vm?.Contenu is not { } contenu) return;
        var accent = (Brush)(TryFindResource("B.Accent") ?? Brushes.DodgerBlue);
        foreach (var e in contenu.Elements)
        {
            if (!_vm.SurPageAffichee(e)) continue;
            var choisi = _vm.Selections.Contains(e);
            var (x, y, l, h) = Boite(e);
            var cadre = new Rectangle
            {
                Width = Math.Max(l, 2), Height = Math.Max(h, 2), IsHitTestVisible = false,
                Stroke = choisi ? accent : new SolidColorBrush(Color.FromArgb(e.Masque ? (byte)0x90 : (byte)0x40, 0x18, 0x5F, 0xA5)),
                StrokeThickness = choisi ? 1.4 : 0.7,
                StrokeDashArray = choisi && !e.Masque ? null : [3, 3],
                Fill = e.Masque ? new SolidColorBrush(Color.FromArgb(0x18, 0x80, 0x80, 0x80)) : Brushes.Transparent,
            };
            Canvas.SetLeft(cadre, x);
            Canvas.SetTop(cadre, y);
            Interaction.Children.Add(cadre);
            if (choisi || e.Masque)
            {
                var etiquette = new TextBlock
                {
                    Text = (e.Verrouille ? "🔒 " : "") + (e.Masque ? "(masqué) " : "") + e.Nom, FontSize = 9, Foreground = Brushes.White,
                    Background = choisi ? accent : Brushes.Gray, Padding = new Thickness(3, 0, 3, 0), IsHitTestVisible = false,
                };
                Canvas.SetLeft(etiquette, x);
                Canvas.SetTop(etiquette, Math.Max(y - 13, 0));
                Interaction.Children.Add(etiquette);
            }
        }
        if (_vm.Selection is { Verrouille: false } s && _vm.Selections.Count == 1 && _vm.SurPageAffichee(s))
        {
            var (x, y, l, h) = Boite(s);
            foreach (var (nom, px, py) in Poignees(x, y, l, h, s.Type == TypeElement.Ligne))
            {
                var p = new Rectangle { Width = Poignee, Height = Poignee, Fill = Brushes.White, Stroke = accent, StrokeThickness = 1.2, Tag = nom, Cursor = Curseur(nom) };
                Canvas.SetLeft(p, px - Poignee / 2);
                Canvas.SetTop(p, py - Poignee / 2);
                Interaction.Children.Add(p);
            }
        }
    }

    private static (double X, double Y, double L, double H) Boite(ElementModele e) =>
        e.Type == TypeElement.Ligne
            ? (Math.Min(e.X, e.X + e.Largeur) * Mm - 2, Math.Min(e.Y, e.Y + e.Hauteur) * Mm - 2, Math.Abs(e.Largeur) * Mm + 4, Math.Abs(e.Hauteur) * Mm + 4)
            : (e.X * Mm, e.Y * Mm, e.Largeur * Mm, e.Hauteur * Mm);

    private static IEnumerable<(string Nom, double X, double Y)> Poignees(double x, double y, double l, double h, bool trait)
    {
        if (trait)
        {
            yield return ("debut", x + 2, y + 2);
            yield return ("fin", x + l - 2, y + h - 2);
            yield break;
        }
        yield return ("hg", x, y);
        yield return ("h", x + l / 2, y);
        yield return ("hd", x + l, y);
        yield return ("d", x + l, y + h / 2);
        yield return ("bd", x + l, y + h);
        yield return ("b", x + l / 2, y + h);
        yield return ("bg", x, y + h);
        yield return ("g", x, y + h / 2);
    }

    private static Cursor Curseur(string poignee) => poignee switch
    {
        "hg" or "bd" => Cursors.SizeNWSE,
        "hd" or "bg" => Cursors.SizeNESW,
        "h" or "b" => Cursors.SizeNS,
        "g" or "d" => Cursors.SizeWE,
        _ => Cursors.Cross,
    };

    /// <summary>Règles en mm (graduation tous les 5 mm, chiffres tous les 10 mm).</summary>
    private void DessinerRegles()
    {
        RegleHaut.Width = RenduModele.A4.Width;
        RegleGauche.Height = RenduModele.A4.Height;
        var trait = new SolidColorBrush(Color.FromRgb(0x8A, 0x91, 0x9C));
        for (var mm = 0; mm <= 297; mm += 5)
        {
            var long_ = mm % 10 == 0;
            if (mm <= 210)
            {
                RegleHaut.Children.Add(new Line { X1 = mm * Mm, X2 = mm * Mm, Y1 = long_ ? 8 : 13, Y2 = 18, Stroke = trait, StrokeThickness = 0.7 });
                if (long_ && mm > 0 && mm < 210) Ajouter(RegleHaut, mm.ToString(), mm * Mm + 2, 0);
            }
            RegleGauche.Children.Add(new Line { Y1 = mm * Mm, Y2 = mm * Mm, X1 = long_ ? 8 : 13, X2 = 18, Stroke = trait, StrokeThickness = 0.7 });
            if (long_ && mm > 0 && mm < 297) Ajouter(RegleGauche, mm.ToString(), 1, mm * Mm + 1);
        }

        static void Ajouter(Canvas c, string texte, double x, double y)
        {
            var t = new TextBlock { Text = texte, FontSize = 8, Foreground = Brushes.DimGray };
            Canvas.SetLeft(t, x);
            Canvas.SetTop(t, y);
            c.Children.Add(t);
        }
    }

    // ---------- Souris ----------

    private void SourisBas(object sender, MouseButtonEventArgs e)
    {
        if (_vm?.Contenu is not { } contenu) return;
        Interaction.Focus();
        var p = e.GetPosition(Interaction);
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        // Une poignée de la sélection ?
        if (e.OriginalSource is Rectangle { Tag: string nom } && _vm.Selection is { } s)
        {
            Commencer(p, nom, [s]);
            return;
        }

        // L'élément du dessus sous la souris (les masqués aussi : on peut les reprendre).
        ElementModele? touche = null;
        for (var i = contenu.Elements.Count - 1; i >= 0; i--)
        {
            var el = contenu.Elements[i];
            if (!_vm.SurPageAffichee(el)) continue;
            var (x, y, l, h) = Boite(el);
            if (p.X >= x - 2 && p.X <= x + l + 2 && p.Y >= y - 2 && p.Y <= y + h + 2)
            {
                touche = el;
                break;
            }
        }
        // Un clic sur un élément déjà choisi garde la sélection multiple (pour la déplacer).
        if (touche is null || !_vm.Selections.Contains(touche) || ctrl) _vm.Selectionner(touche, ctrl);
        else _vm.Selection = touche;
        if (touche is not null && _vm.Selections.Contains(touche)) Commencer(p, null, _vm.Selections.ToList());
        e.Handled = true;
    }

    private void Commencer(Point p, string? poignee, List<ElementModele> elements)
    {
        _depart = p;
        _poignee = poignee;
        _aBouge = false;
        _origines = elements.Where(x => !x.Verrouille).Select(x => (x, x.X, x.Y, x.Largeur, x.Hauteur)).ToList();
        Interaction.CaptureMouse();
    }

    private void SourisDeplace(object sender, MouseEventArgs e)
    {
        if (_depart is not { } depart || _vm is null || _origines.Count == 0) return;
        var p = e.GetPosition(Interaction);
        var dx = (p.X - depart.X) / Mm;
        var dy = (p.Y - depart.Y) / Mm;
        if (!_aBouge && Math.Abs(dx) < 0.4 && Math.Abs(dy) < 0.4) return;
        _aBouge = true;
        var aimante = _vm.Aimantation && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        double A(double v) => aimante ? Math.Round(v) : Math.Round(v, 1);

        if (_poignee is null)
        {
            // Le premier élément s'aimante à la grille ; les autres suivent du même écart.
            var (_, x0, y0, _, _) = _origines[0];
            var ddx = A(x0 + dx) - x0;
            var ddy = A(y0 + dy) - y0;
            foreach (var (el, x, y, _, _) in _origines)
            {
                el.X = Math.Round(x + ddx, 2);
                el.Y = Math.Round(y + ddy, 2);
            }
        }
        else
        {
            var (el, x, y, l, h) = _origines[0];
            if (el.Type == TypeElement.Ligne)
            {
                if (_poignee == "debut")
                {
                    el.X = A(x + dx);
                    el.Y = A(y + dy);
                    el.Largeur = Math.Round(x + l - el.X, 2);
                    el.Hauteur = Math.Round(y + h - el.Y, 2);
                }
                else
                {
                    el.Largeur = Math.Round(A(x + l + dx) - x, 2);
                    el.Hauteur = Math.Round(A(y + h + dy) - y, 2);
                }
            }
            else
            {
                double gauche = x, haut = y, droite = x + l, bas = y + h;
                if (_poignee.Contains('g')) gauche = Math.Min(A(x + dx), droite - 1);
                if (_poignee.Contains('d')) droite = Math.Max(A(x + l + dx), gauche + 1);
                if (_poignee.StartsWith('h')) haut = Math.Min(A(y + dy), bas - 1);
                if (_poignee.StartsWith('b')) bas = Math.Max(A(y + h + dy), haut + 1);
                el.X = Math.Round(gauche, 2);
                el.Y = Math.Round(haut, 2);
                el.Largeur = Math.Round(droite - gauche, 2);
                el.Hauteur = Math.Round(bas - haut, 2);
            }
        }
        DessinerInteraction();
    }

    private void SourisHaut(object sender, MouseButtonEventArgs e)
    {
        if (_depart is null) return;
        _depart = null;
        _poignee = null;
        _origines = [];
        Interaction.ReleaseMouseCapture();
        if (_aBouge) _vm?.Instantane();
    }

    // ---------- Clavier ----------

    private void Clavier(object sender, KeyEventArgs e)
    {
        if (_vm is null) return;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var maj = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (ctrl && e.Key == Key.S)
        {
            _vm.EnregistrerCommand.Execute(null);
            e.Handled = true;
            return;
        }
        // Dans une case de saisie, le clavier reste à la case (Ctrl+Z annule la frappe).
        if (Keyboard.FocusedElement is TextBoxBase or ComboBox) return;
        if (!Interaction.IsKeyboardFocusWithin && !ListeCalques.IsKeyboardFocusWithin) return;
        var pas = ctrl ? 0.1 : maj ? 5 : 1;
        switch (e.Key)
        {
            case Key.Left: _vm.Deplacer(-pas, 0); break;
            case Key.Right: _vm.Deplacer(pas, 0); break;
            case Key.Up: _vm.Deplacer(0, -pas); break;
            case Key.Down: _vm.Deplacer(0, pas); break;
            case Key.Delete: _vm.SupprimerCommand.Execute(null); break;
            case Key.D when ctrl: _vm.DupliquerCommand.Execute(null); break;
            case Key.Z when ctrl: _vm.AnnulerCommand.Execute(null); break;
            case Key.Y when ctrl: _vm.RetablirCommand.Execute(null); break;
            case Key.Escape: _vm.Selectionner(null); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---------- Menus ----------

    private void OuvrirMenuPlus(object sender, RoutedEventArgs e)
    {
        if (BoutonPlus.ContextMenu is not { } menu) return;
        menu.DataContext = DataContext;
        menu.PlacementTarget = BoutonPlus;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>Sélecteur de variables : insère {variable} là où est le curseur, sans taper d'accolades.</summary>
    private void OuvrirVariables(object sender, RoutedEventArgs e)
    {
        if (_vm is null || sender is not Button bouton) return;
        var cible = bouton == BoutonVariableCode ? ChampCode : ChampTexte;
        var menu = new ContextMenu { PlacementTarget = bouton, Placement = PlacementMode.Bottom };
        foreach (var groupe in _vm.GroupesVariables)
        {
            var sous = new MenuItem { Header = groupe.Groupe };
            foreach (var v in groupe.Variables)
            {
                var item = new MenuItem { Header = $"{v.Libelle}   ({v.Exemple})" };
                item.Click += (_, _) => Inserer(cible, v.Balise);
                sous.Items.Add(item);
            }
            menu.Items.Add(sous);
        }
        menu.IsOpen = true;
    }

    private static void Inserer(TextBox champ, string texte)
    {
        var position = Math.Clamp(champ.CaretIndex, 0, champ.Text.Length);
        champ.Text = champ.Text.Insert(position, texte);
        champ.CaretIndex = position + texte.Length;
        champ.Focus();
    }
}
