using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Impression;
using TruckParts.Services.Ventes;

namespace TruckParts.App.ViewModels;

/// <summary>Un groupe du sélecteur de variables (Magasin, Document, Client…).</summary>
public sealed record GroupeVariables(string Groupe, IReadOnlyList<VariableInfo> Variables);

/// <summary>
/// Paramètres › Modèles de documents (docs/11) : l'éditeur complet des modèles A4 (éléments posés librement sur la page,
/// calques, alignement, variables, plusieurs pages, papier pré-imprimé, versions, import / export), l'éditeur simple du
/// ticket 80 mm, et les imprimantes avec leur calibrage.
/// </summary>
public sealed partial class ModelesDocumentsViewModel(ParametresService parametres, ModeleService modeles, ServiceImpression impression) : ModuleViewModel
{
    // ---------- Listes des choix ----------

    public IReadOnlyList<Choix<TypeModele>> TypesModeles { get; } =
        Enum.GetValues<TypeModele>().Select(t => new Choix<TypeModele>(t, ModelesDepart.NomType(t))).ToList();
    public IReadOnlyList<string> Departs { get; } = ModelesDepart.Noms;
    public IReadOnlyList<string> Polices { get; } = Fonts.SystemFontFamilies.Select(f => f.Source).Order().ToList();

    /// <summary>Polices d'un élément : vide = celle de la page. Arial, Tahoma et Segoe UI écrivent aussi l'arabe.</summary>
    public IReadOnlyList<Choix<string>> PolicesElement { get; } =
        [new("", "Police de la page"), .. Fonts.SystemFontFamilies.Select(f => f.Source).Order().Select(f => new Choix<string>(f, f))];
    public IReadOnlyList<Choix<string>> ConditionsColonnes { get; } =
    [
        new("", "Toujours"), new("document.chiffre", "Document avec les prix"), new("document.chiffre & lignes.remise", "Avec les prix et une remise"),
        new("lignes.remise", "Au moins une ligne avec remise"), new("!document.chiffre", "Document sans les prix"),
    ];
    public IReadOnlyList<string> Couleurs { get; } = ["#185FA5", "#0C447C", "#3B6D11", "#A32D2D", "#854F0B", "#5A2D82", "#1C1F24", "#5F6670", "#FFFFFF"];
    public IReadOnlyList<Choix<VisibilitePage>> Visibilites { get; } =
    [
        new(VisibilitePage.ToutesLesPages, "Toutes les pages"), new(VisibilitePage.PremierePage, "Première page"),
        new(VisibilitePage.DernierePage, "Dernière page"), new(VisibilitePage.PagesSuivantes, "Pages suivantes (pas la 1re)"),
    ];
    public IReadOnlyList<Choix<AlignementTexte>> Alignements { get; } =
        [new(AlignementTexte.Gauche, "Gauche"), new(AlignementTexte.Centre, "Centre"), new(AlignementTexte.Droite, "Droite"), new(AlignementTexte.Justifie, "Justifié")];
    public IReadOnlyList<Choix<AlignementVertical>> AlignementsVerticaux { get; } =
        [new(AlignementVertical.Haut, "En haut"), new(AlignementVertical.Milieu, "Au milieu"), new(AlignementVertical.Bas, "En bas")];
    public IReadOnlyList<Choix<BorduresTableau>> Bordures { get; } =
    [
        new(BorduresTableau.Aucune, "Aucune"), new(BorduresTableau.Horizontales, "Trait sous chaque ligne"),
        new(BorduresTableau.Grille, "Grille (cadre et colonnes)"), new(BorduresTableau.Cadre, "Cadre seulement"),
    ];
    public IReadOnlyList<int> Rotations { get; } = [0, 90];
    public IReadOnlyList<Choix<string>> Conditions { get; } =
    [
        new("", "Toujours"), new("document.chiffre", "Document avec les prix"), new("!document.chiffre", "Document sans les prix (BL non chiffré)"),
        new("lignes.remise", "Au moins une ligne avec remise"), new("magasin.logo", "Un logo est choisi dans « Société »"),
        new("total.detail", "Il y a une remise ou une consigne"), new("total.partiel", "Facture payée en partie"),
        new("document.note", "Le document a une note"), new("document.origine", "Le document vient d'un autre"),
        new("vehicule.immatriculation", "Un camion est indiqué"), new("client.identifiants", "Le client a un RC / NIF"),
    ];
    public IReadOnlyList<Choix<string>> ChampsLigne { get; } = Variables.ChampsLigne.Select(v => new Choix<string>(v.Code, v.Libelle)).ToList();
    public IReadOnlyList<Choix<string>> ChampsTotaux { get; } =
    [
        new("total.brut", "Total avant remise"), new("total.remise", "Remise"), new("total.consigne", "Consignes"), new("total.net", "Net à payer"),
        new("total.paye", "Déjà payé"), new("total.reste", "Reste à payer"), new("releve.ouverture", "Solde d'ouverture (relevé)"),
        new("releve.solde", "Solde de clôture (relevé)"),
    ];
    public IReadOnlyList<GroupeVariables> GroupesVariables { get; } =
        Variables.Catalogue.GroupBy(v => v.Groupe).Select(g => new GroupeVariables(g.Key, g.ToList())).ToList();
    public IReadOnlyList<int> LignesExemples { get; } = [3, 12, 40];
    public IReadOnlyList<Choix<double>> Zooms { get; } =
        [new(0.5, "50 %"), new(0.75, "75 %"), new(1, "100 %"), new(1.25, "125 %"), new(1.5, "150 %"), new(2, "200 %")];
    public IReadOnlyList<Choix<string>> ChoixApresVente { get; } =
        [new("Apercu", "Montrer l'aperçu"), new("Direct", "Imprimer directement"), new("Rien", "Ne rien imprimer")];

    // ---------- Modèles ----------

    [ObservableProperty] private ObservableCollection<ModeleResume> _modeles = [];
    [ObservableProperty] private ModeleResume? _modeleChoisi;
    [ObservableProperty] private ModeleContenu? _contenu;
    [ObservableProperty] private string _nomModele = "";
    [ObservableProperty] private bool _modifie;
    [ObservableProperty] private ObservableCollection<VersionResume> _versions = [];
    [ObservableProperty] private bool _historiqueVisible;

    [ObservableProperty] private bool _nouveauVisible;
    [ObservableProperty] private string _nouveauNom = "";
    [ObservableProperty] private Choix<TypeModele>? _nouveauType;
    [ObservableProperty] private string _nouveauDepart = ModelesDepart.Classique;
    [ObservableProperty] private string? _nouveauCouleur;

    // ---------- Édition ----------

    /// <summary>L'élément dont les propriétés sont affichées à droite (le dernier cliqué).</summary>
    [ObservableProperty] private ElementModele? _selection;
    public ObservableCollection<ElementModele> Selections { get; } = [];

    /// <summary>Calques du dessus vers le fond (l'inverse de l'ordre de dessin).</summary>
    public ObservableCollection<ElementModele> Calques { get; } = [];
    public ObservableCollection<AvertissementModele> Avertissements { get; } = [];

    [ObservableProperty] private IReadOnlyList<PageComposee> _pages = [];
    [ObservableProperty] private int _pageAffichee = 1;
    [ObservableProperty] private int _lignesExemple = 3;
    [ObservableProperty] private Choix<double>? _zoom;
    [ObservableProperty] private bool _grille = true;
    [ObservableProperty] private bool _aimantation = true;

    /// <summary>Montre les noms des variables ({client.nom}) au lieu de l'exemple.</summary>
    [ObservableProperty] private bool _afficherVariables;

    /// <summary>Change à chaque nouveau dessin de la page (la vue redessine).</summary>
    public event EventHandler? PageRedessinee;

    private SocieteInfo _societe = new();
    private readonly List<string> _historique = [];
    private int _position = -1;
    private string _enregistre = "";
    private bool _chargement;
    private DispatcherTimer? _minuterieRendu;
    private DispatcherTimer? _minuterieHistorique;
    private ModeleContenu? _abonne;

    // ---------- Ticket et imprimantes ----------

    [ObservableProperty] private ModelesImpression _reglages = new();
    [ObservableProperty] private Choix<string>? _apresVente;
    [ObservableProperty] private FlowDocument? _apercuTicket;
    [ObservableProperty] private IReadOnlyList<string> _imprimantes = [];
    [ObservableProperty] private CalibrationImpression _calibration = new();
    [ObservableProperty] private CalibrationImprimante _calibrationA4 = new();

    public override async Task ChargerAsync()
    {
        _societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        Zoom ??= Zooms[2];
        NouveauType ??= TypesModeles[0];
        Reglages = await parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        ApresVente = ChoixApresVente.FirstOrDefault(c => c.Valeur == Reglages.ApresVente) ?? ChoixApresVente[0];
        Calibration = await parametres.LireAsync<CalibrationImpression>(ClesParametres.CalibrationImpression);
        Imprimantes = ImpressionDocuments.Imprimantes();
        CalibrationA4 = CalibrationPour(Reglages.ImprimanteA4);
        await ChargerListeAsync(ModeleChoisi?.Id);
        await ActualiserTicketAsync();
    }

    private async Task ChargerListeAsync(int? selection)
    {
        var liste = await modeles.ListerAsync();
        _chargement = true;
        Modeles = new ObservableCollection<ModeleResume>(liste);
        _chargement = false;
        var cible = liste.FirstOrDefault(m => m.Id == selection) ?? liste.FirstOrDefault(m => m.Type == TypeModele.Facture && m.ParDefaut) ?? liste.FirstOrDefault();
        if (cible is not null && cible.Id == ModeleChoisi?.Id && Contenu is not null)
        {
            _chargement = true;
            ModeleChoisi = cible;
            _chargement = false;
            return;
        }
        ModeleChoisi = cible;
    }

    partial void OnModeleChoisiChanged(ModeleResume? oldValue, ModeleResume? newValue)
    {
        if (_chargement || newValue is null || newValue.Id == oldValue?.Id && Contenu is not null) return;
        if (Modifie && oldValue is not null && !Dialogues.Confirmer($"Le modèle « {oldValue.Nom} » a des changements non enregistrés. Les abandonner ?"))
        {
            _chargement = true;
            ModeleChoisi = oldValue;
            _chargement = false;
            return;
        }
        _ = ExecuterAsync(() => OuvrirAsync(newValue.Id));
    }

    private async Task OuvrirAsync(int id)
    {
        var ouvert = await modeles.LireAsync(id);
        if (ouvert is null) return;
        NomModele = ouvert.Modele.Nom;
        _historique.Clear();
        _position = -1;
        Selectionner(null);
        Remplacer(ouvert.Contenu);
        _enregistre = ModeleJson.Ecrire(ouvert.Contenu);
        Instantane();
        Modifie = false;
        HistoriqueVisible = false;
        PageAffichee = 1;
        Message = null;
    }

    public TypeModele TypeCourant => ModeleChoisi?.Type ?? TypeModele.Facture;

    // ---------- Suivi des changements (dessin, annuler / rétablir) ----------

    /// <summary>Met un nouveau contenu dans l'éditeur et s'abonne à ses changements.</summary>
    private void Remplacer(ModeleContenu contenu)
    {
        if (_abonne is not null) Desabonner(_abonne);
        Contenu = contenu;
        _abonne = contenu;
        Abonner(contenu);
        ReconstruireCalques();
        Recomposer();
    }

    private void Abonner(ModeleContenu c)
    {
        c.Page.PropertyChanged += SurChangement;
        c.Elements.CollectionChanged += SurCollection;
        foreach (var e in c.Elements) AbonnerElement(e);
    }

    private void Desabonner(ModeleContenu c)
    {
        c.Page.PropertyChanged -= SurChangement;
        c.Elements.CollectionChanged -= SurCollection;
        foreach (var e in c.Elements) DesabonnerElement(e);
    }

    private void AbonnerElement(ElementModele e)
    {
        e.PropertyChanged += SurChangement;
        e.Colonnes.CollectionChanged += SurCollection;
        e.LignesTotaux.CollectionChanged += SurCollection;
        foreach (var c in e.Colonnes) c.PropertyChanged += SurChangement;
        foreach (var l in e.LignesTotaux) l.PropertyChanged += SurChangement;
    }

    private void DesabonnerElement(ElementModele e)
    {
        e.PropertyChanged -= SurChangement;
        e.Colonnes.CollectionChanged -= SurCollection;
        e.LignesTotaux.CollectionChanged -= SurCollection;
        foreach (var c in e.Colonnes) c.PropertyChanged -= SurChangement;
        foreach (var l in e.LignesTotaux) l.PropertyChanged -= SurChangement;
    }

    private void SurCollection(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var o in e.OldItems ?? Array.Empty<object>())
        {
            if (o is ElementModele el) DesabonnerElement(el);
            else if (o is INotifyPropertyChanged n) n.PropertyChanged -= SurChangement;
        }
        foreach (var o in e.NewItems ?? Array.Empty<object>())
        {
            if (o is ElementModele el) AbonnerElement(el);
            else if (o is INotifyPropertyChanged n) n.PropertyChanged += SurChangement;
        }
        if (ReferenceEquals(sender, Contenu?.Elements)) ReconstruireCalques();
        Change();
    }

    private void SurChangement(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ElementModele.Nom) or nameof(ElementModele.Masque) or nameof(ElementModele.Verrouille))
            OnPropertyChanged(nameof(Calques));
        Change();
    }

    private void Change()
    {
        Modifie = Contenu is not null && ModeleJson.Ecrire(Contenu) != _enregistre;
        _minuterieRendu ??= Minuterie(70, Recomposer);
        _minuterieRendu.Stop();
        _minuterieRendu.Start();
        _minuterieHistorique ??= Minuterie(600, Instantane);
        _minuterieHistorique.Stop();
        _minuterieHistorique.Start();
    }

    private static DispatcherTimer Minuterie(int ms, Action action)
    {
        var minuterie = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        minuterie.Tick += (_, _) =>
        {
            minuterie.Stop();
            action();
        };
        return minuterie;
    }

    /// <summary>Garde l'état actuel pour « Annuler » (s'il a changé).</summary>
    public void Instantane()
    {
        if (Contenu is null) return;
        var json = ModeleJson.Ecrire(Contenu);
        if (_position >= 0 && _historique[_position] == json) return;
        if (_position < _historique.Count - 1) _historique.RemoveRange(_position + 1, _historique.Count - _position - 1);
        _historique.Add(json);
        if (_historique.Count > 150) _historique.RemoveAt(0);
        _position = _historique.Count - 1;
        AnnulerCommand.NotifyCanExecuteChanged();
        RetablirCommand.NotifyCanExecuteChanged();
    }

    private bool PeutAnnuler() => _position > 0;
    private bool PeutRetablir() => _position >= 0 && _position < _historique.Count - 1;

    [RelayCommand(CanExecute = nameof(PeutAnnuler))]
    private void Annuler()
    {
        _minuterieHistorique?.Stop();
        Instantane();
        if (!PeutAnnuler()) return;
        _position--;
        Restaurer(_historique[_position]);
    }

    [RelayCommand(CanExecute = nameof(PeutRetablir))]
    private void Retablir()
    {
        if (!PeutRetablir()) return;
        _position++;
        Restaurer(_historique[_position]);
    }

    private void Restaurer(string json)
    {
        var ids = Selections.Select(s => s.Id).ToList();
        Remplacer(ModeleJson.Lire(json));
        Selections.Clear();
        foreach (var e in Contenu!.Elements.Where(e => ids.Contains(e.Id))) Selections.Add(e);
        Selection = Selections.LastOrDefault();
        Modifie = json != _enregistre;
        AnnulerCommand.NotifyCanExecuteChanged();
        RetablirCommand.NotifyCanExecuteChanged();
    }

    private void ReconstruireCalques()
    {
        Calques.Clear();
        if (Contenu is null) return;
        for (var i = Contenu.Elements.Count - 1; i >= 0; i--) Calques.Add(Contenu.Elements[i]);
    }

    // ---------- Dessin de la page et contrôles ----------

    partial void OnLignesExempleChanged(int value) => Recomposer();
    partial void OnAfficherVariablesChanged(bool value) => Recomposer();
    partial void OnPageAfficheeChanged(int value) => PageRedessinee?.Invoke(this, EventArgs.Empty);

    public PageComposee? PageCourante => Pages.Count == 0 ? null : Pages[Math.Clamp(PageAffichee, 1, Pages.Count) - 1];
    public string TextePages => Pages.Count <= 1 ? "1 page" : $"Page {Math.Clamp(PageAffichee, 1, Pages.Count)} / {Pages.Count}";

    public void Recomposer()
    {
        if (Contenu is null) return;
        var donnees = AfficherVariables ? DonneesVariables(TypeCourant) : DonneesImpression.Exemple(TypeCourant, _societe, LignesExemple);
        Pages = MiseEnPage.Composer(Contenu, donnees);
        if (PageAffichee > Pages.Count) PageAffichee = Pages.Count;
        OnPropertyChanged(nameof(PageCourante));
        OnPropertyChanged(nameof(TextePages));
        Avertissements.Clear();
        foreach (var a in VerificationModele.Verifier(Contenu, TypeCourant, _societe, f => RenduModele.TaillePixels(modeles.CheminImage(f))))
            Avertissements.Add(a);
        PageRedessinee?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Chaque variable s'affiche sous son nom : on voit où tombe chaque information.</summary>
    private DonneesImpression DonneesVariables(TypeModele type)
    {
        var d = DonneesImpression.Exemple(type, _societe, LignesExemple);
        foreach (var v in Variables.Catalogue.Where(v => v.Code is not ("page" or "pages" or "magasin.logo"))) d.Valeurs[v.Code] = v.Balise;
        for (var i = 0; i < d.Lignes.Count; i++)
            d.Lignes[i] = d.Lignes[i] with { Champs = d.Lignes[i].Champs.ToDictionary(c => c.Key, c => "{" + c.Key + "}") };
        return d;
    }

    /// <summary>L'élément est-il sur la page affichée (première, dernière, toutes…) ?</summary>
    public bool SurPageAffichee(ElementModele e)
    {
        var n = Math.Clamp(PageAffichee, 1, Math.Max(Pages.Count, 1));
        var total = Math.Max(Pages.Count, 1);
        return e.Visibilite switch
        {
            VisibilitePage.PremierePage => n == 1,
            VisibilitePage.DernierePage => n == total,
            VisibilitePage.PagesSuivantes => n > 1,
            _ => true,
        };
    }

    public string? CheminImage(string fichier) => impression.CheminImage(fichier);

    [RelayCommand]
    private void PageSuivante()
    {
        if (PageAffichee < Pages.Count) PageAffichee++;
        OnPropertyChanged(nameof(TextePages));
    }

    [RelayCommand]
    private void PagePrecedente()
    {
        if (PageAffichee > 1) PageAffichee--;
        OnPropertyChanged(nameof(TextePages));
    }

    /// <summary>« Afficher » sur un avertissement : ré-affiche l'élément masqué, ou ajoute le champ manquant.</summary>
    [RelayCommand]
    private void Corriger(AvertissementModele? a)
    {
        if (a is null || Contenu is null) return;
        if (a.ElementId is { } id && Contenu.Elements.FirstOrDefault(e => e.Id == id) is { } element)
        {
            if (element.Masque) element.Masque = false;
            Selectionner(element);
            return;
        }
        if (a.VariableManquante is { } variable)
        {
            var info = Variables.Catalogue.FirstOrDefault(v => v.Code == variable);
            var etiquette = variable switch
            {
                "magasin.rc" => "RC ", "magasin.nif" => "NIF ", "magasin.nis" => "NIS ", "magasin.ai" => "AI ", "document.numero" => "N° ",
                "document.date" => "Date : ", "total.lettres" => "Arrêtée la présente facture à la somme de : ", _ => "",
            };
            var nouveau = new ElementModele
            {
                Type = TypeElement.Texte, Nom = info?.Libelle ?? variable, Texte = etiquette + "{" + variable + "}",
                X = 120, Y = 60 + Contenu.Elements.Count % 10 * 6, Largeur = variable == "total.lettres" ? 80 : 70, Hauteur = variable == "total.lettres" ? 10 : 5,
            };
            Contenu.Elements.Add(nouveau);
            Selectionner(nouveau);
            Succes($"« {nouveau.Nom} » ajouté sur la page : placez-le où vous voulez.");
        }
    }

    // ---------- Sélection ----------

    /// <summary>Sélectionne un élément ; avec <paramref name="ajouter"/> (Ctrl), l'ajoute ou le retire de la sélection.</summary>
    public void Selectionner(ElementModele? element, bool ajouter = false)
    {
        if (!ajouter) Selections.Clear();
        if (element is not null)
        {
            if (ajouter && Selections.Contains(element)) Selections.Remove(element);
            else if (!Selections.Contains(element)) Selections.Add(element);
        }
        Selection = Selections.LastOrDefault();
        OnPropertyChanged(nameof(NombreSelectionnes));
    }

    public int NombreSelectionnes => Selections.Count;

    partial void OnSelectionChanged(ElementModele? value)
    {
        OnPropertyChanged(nameof(EstTexte));
        OnPropertyChanged(nameof(EstImage));
        OnPropertyChanged(nameof(EstForme));
        OnPropertyChanged(nameof(EstLigne));
        OnPropertyChanged(nameof(EstTableau));
        OnPropertyChanged(nameof(EstTotaux));
        OnPropertyChanged(nameof(EstCode));
        OnPropertyChanged(nameof(AvecCadre));
        OnPropertyChanged(nameof(AvecPolice));
        OnPropertyChanged(nameof(RienDeSelectionne));
        if (value is not null && !Selections.Contains(value)) Selectionner(value);
        PageRedessinee?.Invoke(this, EventArgs.Empty);
    }

    public bool RienDeSelectionne => Selection is null;
    public bool EstTexte => Selection?.Type == TypeElement.Texte;
    public bool EstImage => Selection?.Type == TypeElement.Image;
    public bool EstForme => Selection?.Type is TypeElement.Rectangle or TypeElement.Ellipse;
    public bool EstLigne => Selection?.Type == TypeElement.Ligne;
    public bool EstTableau => Selection?.Type == TypeElement.Tableau;
    public bool EstTotaux => Selection?.Type == TypeElement.Totaux;
    public bool EstCode => Selection?.Type is TypeElement.CodeBarres or TypeElement.CodeQr;
    public bool AvecCadre => Selection?.Type is TypeElement.Texte or TypeElement.Totaux or TypeElement.Tableau;
    public bool AvecPolice => Selection?.Type is TypeElement.Texte or TypeElement.Tableau or TypeElement.Totaux;

    // ---------- Ajouter des éléments ----------

    [RelayCommand]
    private void Ajouter(string? quoi)
    {
        if (Contenu is null || quoi is null) return;
        var e = quoi switch
        {
            "Texte" => new ElementModele { Type = TypeElement.Texte, Nom = "Texte", Texte = "Nouveau texte", Largeur = 60, Hauteur = 7 },
            "Titre" => new ElementModele { Type = TypeElement.Texte, Nom = "Titre", Texte = ModelesDepart.NomType(TypeCourant).ToUpperInvariant(), Largeur = 80, Hauteur = 11, Taille = 20, Gras = true },
            "Logo" => new ElementModele { Type = TypeElement.Image, Nom = "Logo", Fichier = "{magasin.logo}", Condition = "magasin.logo", Largeur = 30, Hauteur = 22, Preimprime = true },
            "Image" => ImageChoisie(),
            "Rectangle" => new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre", Largeur = 60, Hauteur = 25, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5 },
            "Ellipse" => new ElementModele { Type = TypeElement.Ellipse, Nom = "Cercle", Largeur = 25, Hauteur = 25, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3 },
            "Ligne" => new ElementModele { Type = TypeElement.Ligne, Nom = "Trait", Largeur = 80, Hauteur = 0, EpaisseurBordure = 0.3 },
            "Tableau" => NouveauTableau(),
            "Totaux" => NouveauxTotaux(),
            "CodeQr" => new ElementModele { Type = TypeElement.CodeQr, Nom = "Code QR", Largeur = 20, Hauteur = 20 },
            "CodeBarres" => new ElementModele { Type = TypeElement.CodeBarres, Nom = "Code-barres", Largeur = 50, Hauteur = 10 },
            _ => null,
        };
        if (e is null) return;
        if (e.X == 0 && e.Y == 0)
        {
            // Au milieu de la page, un peu décalé à chaque ajout pour ne pas empiler.
            var decalage = Contenu.Elements.Count % 8 * 4;
            e.X = Math.Round(Math.Clamp(105 - e.Largeur / 2 + decalage, 10, 200 - e.Largeur));
            e.Y = Math.Round(Math.Clamp(120 + decalage, 10, 287 - e.Hauteur));
        }
        Contenu.Elements.Add(e);
        Selectionner(e);
    }

    private ElementModele? ImageChoisie()
    {
        var chemin = Dialogues.ChoisirFichier("Choisir une image (cachet, signature, marque…)", Dialogues.FiltreImages);
        if (chemin is null) return null;
        var r = modeles.ImporterImage(chemin);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return null;
        }
        var (l, h) = TailleImage(r.Valeur!, 40);
        return new ElementModele { Type = TypeElement.Image, Nom = Path.GetFileNameWithoutExtension(chemin), Fichier = r.Valeur, Largeur = l, Hauteur = h };
    }

    /// <summary>Taille de départ d'une image (largeur donnée, hauteur selon ses proportions).</summary>
    private (double Largeur, double Hauteur) TailleImage(string fichier, double largeur)
    {
        var px = RenduModele.TaillePixels(modeles.CheminImage(fichier));
        var hauteur = px is { } p && p.Largeur > 0 ? Math.Round(largeur * p.Hauteur / p.Largeur, 1) : largeur * 0.6;
        return (largeur, Math.Max(hauteur, 3));
    }

    private ElementModele? NouveauTableau()
    {
        if (Contenu!.Elements.Any(e => e.Type == TypeElement.Tableau))
        {
            Erreur("Le modèle a déjà un tableau des lignes (un seul est rempli). Sélectionnez-le dans les calques.");
            return null;
        }
        var t = new ElementModele
        {
            Type = TypeElement.Tableau, Nom = "Tableau des lignes", X = 10, Y = 90, Largeur = 190, Hauteur = 120,
            FondEntete = Reglages.CouleurPrincipale, CouleurEntete = "#FFFFFF",
        };
        foreach (var c in TypeCourant == TypeModele.Releve ? ModelesDepart.Creer(TypeModele.Releve, ModelesDepart.Classique).Elements.First(e => e.Type == TypeElement.Tableau).Colonnes
                     : ModelesDepart.Colonnes(TypeCourant, Reglages))
            t.Colonnes.Add(c.Copier());
        return t;
    }

    private ElementModele NouveauxTotaux()
    {
        var depart = ModelesDepart.Creer(TypeCourant, ModelesDepart.Classique).Elements.FirstOrDefault(e => e.Type == TypeElement.Totaux);
        var t = new ElementModele { Type = TypeElement.Totaux, Nom = "Totaux", Largeur = 78, Hauteur = 30, Visibilite = VisibilitePage.DernierePage, CouleurBordure = Reglages.CouleurPrincipale };
        foreach (var l in depart?.LignesTotaux ?? []) t.LignesTotaux.Add(l.Copier());
        return t;
    }

    // ---------- Modifier la sélection ----------

    [RelayCommand]
    private void Supprimer()
    {
        if (Contenu is null || Selections.Count == 0) return;
        foreach (var e in Selections.ToList()) Contenu.Elements.Remove(e);
        Selectionner(null);
    }

    [RelayCommand]
    private void Dupliquer()
    {
        if (Contenu is null || Selections.Count == 0) return;
        var copies = Selections.Select(e =>
        {
            var c = e.Copier();
            c.Nom = e.Nom + " (copie)";
            c.X += 3;
            c.Y += 3;
            c.Verrouille = false;
            return c;
        }).ToList();
        foreach (var c in copies) Contenu.Elements.Add(c);
        Selectionner(null);
        foreach (var c in copies) Selectionner(c, ajouter: true);
    }

    /// <summary>Déplace la sélection (flèches du clavier) ; les éléments verrouillés ne bougent pas.</summary>
    public void Deplacer(double dx, double dy)
    {
        foreach (var e in Selections.Where(e => !e.Verrouille))
        {
            e.X = Math.Round(e.X + dx, 2);
            e.Y = Math.Round(e.Y + dy, 2);
        }
    }

    [RelayCommand]
    private void Ordre(string? sens)
    {
        if (Contenu is null || Selection is null) return;
        var liste = Contenu.Elements;
        var i = liste.IndexOf(Selection);
        var cible = sens switch
        {
            "Devant" => liste.Count - 1,
            "Derriere" => 0,
            "Monter" => Math.Min(i + 1, liste.Count - 1),
            "Descendre" => Math.Max(i - 1, 0),
            _ => i,
        };
        if (cible == i) return;
        var garde = Selection;
        liste.Move(i, cible);
        Selectionner(garde);
    }

    /// <summary>
    /// Aligne les éléments sélectionnés entre eux ; un seul élément s'aligne sur la zone imprimable de la page
    /// (pratique pour centrer un titre).
    /// </summary>
    [RelayCommand]
    private void Aligner(string? sens)
    {
        if (Contenu is null || Selections.Count == 0) return;
        var mobiles = Selections.Where(e => !e.Verrouille).ToList();
        var zone = Selections.Count == 1
            ? MiseEnPage.ZoneImprimable(Contenu.Page)
            : new ZoneMm(Selections.Min(e => e.X), Selections.Min(e => e.Y),
                Selections.Max(e => e.X + e.Largeur) - Selections.Min(e => e.X), Selections.Max(e => e.Y + e.Hauteur) - Selections.Min(e => e.Y));
        foreach (var e in mobiles)
        {
            switch (sens)
            {
                case "Gauche": e.X = zone.X; break;
                case "Centre": e.X = Math.Round(zone.X + (zone.Largeur - e.Largeur) / 2, 2); break;
                case "Droite": e.X = Math.Round(zone.Droite - e.Largeur, 2); break;
                case "Haut": e.Y = zone.Y; break;
                case "Milieu": e.Y = Math.Round(zone.Y + (zone.Hauteur - e.Hauteur) / 2, 2); break;
                case "Bas": e.Y = Math.Round(zone.Bas - e.Hauteur, 2); break;
                case "MemeLargeur" when Selection is { } r: e.Largeur = r.Largeur; break;
                case "MemeHauteur" when Selection is { } r: e.Hauteur = r.Hauteur; break;
            }
        }
    }

    /// <summary>Répartit l'espace entre trois éléments ou plus (horizontalement ou verticalement).</summary>
    [RelayCommand]
    private void Repartir(string? sens)
    {
        if (Selections.Count < 3)
        {
            Erreur("Sélectionnez au moins trois éléments (Ctrl + clic) pour les répartir.");
            return;
        }
        var horizontal = sens == "Horizontal";
        var tries = Selections.OrderBy(e => horizontal ? e.X : e.Y).ToList();
        var debut = horizontal ? tries[0].X : tries[0].Y;
        var fin = horizontal ? tries[^1].X + tries[^1].Largeur : tries[^1].Y + tries[^1].Hauteur;
        var occupe = tries.Sum(e => horizontal ? e.Largeur : e.Hauteur);
        var espace = (fin - debut - occupe) / (tries.Count - 1);
        var position = debut;
        foreach (var e in tries)
        {
            if (!e.Verrouille)
            {
                if (horizontal) e.X = Math.Round(position, 2);
                else e.Y = Math.Round(position, 2);
            }
            position += (horizontal ? e.Largeur : e.Hauteur) + espace;
        }
    }

    [RelayCommand]
    private void ChoisirCouleur(string? couleur)
    {
        // Paramètre « cible|#couleur » : texte, fond, bordure, en-tête…
        if (couleur?.Split('|') is not [var cible, var valeur]) return;
        var v = valeur == "aucune" ? null : valeur;
        var page = Contenu?.Page;
        switch (cible)
        {
            case "Texte" when Selection is { } s: s.Couleur = v; break;
            case "Fond" when Selection is { } s: s.Fond = v; break;
            case "Bordure" when Selection is { } s: s.CouleurBordure = v; break;
            case "FondEntete" when Selection is { } s: s.FondEntete = v; break;
            case "CouleurEntete" when Selection is { } s: s.CouleurEntete = v; break;
            case "FondAlterne" when Selection is { } s: s.FondAlterne = v; break;
            case "Page" when page is not null: page.Couleur = v ?? "#1C1F24"; break;
            case "Filigrane" when page is not null: page.CouleurFiligrane = v ?? "#000000"; break;
            case "Nouveau": NouveauCouleur = v; break;
        }
    }

    [RelayCommand]
    private void ChoisirImageElement()
    {
        if (Selection is not { Type: TypeElement.Image } e) return;
        var chemin = Dialogues.ChoisirFichier("Choisir l'image", Dialogues.FiltreImages);
        if (chemin is null) return;
        var r = modeles.ImporterImage(chemin);
        if (!Verifier(r, "Image chargée.")) return;
        e.Fichier = r.Valeur;
        if (e.Nom is "Image" or "") e.Nom = Path.GetFileNameWithoutExtension(chemin);
    }

    [RelayCommand]
    private void UtiliserLogo()
    {
        if (Selection is not { Type: TypeElement.Image } e) return;
        e.Fichier = "{magasin.logo}";
        e.Condition = "magasin.logo";
    }

    [RelayCommand]
    private void ChoisirFondDePage()
    {
        if (Contenu is null) return;
        var chemin = Dialogues.ChoisirFichier("Image du papier à en-tête (A4 scanné)", Dialogues.FiltreImages);
        if (chemin is null) return;
        var r = modeles.ImporterImage(chemin);
        if (Verifier(r, "Fond de page chargé : il se voit dans l'éditeur ; il ne s'imprime pas en mode « papier pré-imprimé »."))
            Contenu.Page.FondDePage = r.Valeur;
    }

    [RelayCommand]
    private void RetirerFondDePage()
    {
        if (Contenu is not null) Contenu.Page.FondDePage = null;
    }

    // ----- Colonnes du tableau et lignes des totaux -----

    [RelayCommand]
    private void AjouterColonne()
    {
        if (Selection is not { Type: TypeElement.Tableau } t) return;
        var libre = Variables.ChampsLigne.FirstOrDefault(c => t.Colonnes.All(x => x.Champ != c.Code)) ?? Variables.ChampsLigne[0];
        t.Colonnes.Add(new ColonneTableau { Champ = libre.Code, Titre = libre.Libelle, Largeur = 20 });
    }

    [RelayCommand]
    private void RetirerColonne(ColonneTableau? c)
    {
        if (Selection is { Type: TypeElement.Tableau } t && c is not null) t.Colonnes.Remove(c);
    }

    [RelayCommand]
    private void MonterColonne(ColonneTableau? c)
    {
        if (Selection is not { Type: TypeElement.Tableau } t || c is null) return;
        var i = t.Colonnes.IndexOf(c);
        if (i > 0) t.Colonnes.Move(i, i - 1);
    }

    [RelayCommand]
    private void DescendreColonne(ColonneTableau? c)
    {
        if (Selection is not { Type: TypeElement.Tableau } t || c is null) return;
        var i = t.Colonnes.IndexOf(c);
        if (i >= 0 && i < t.Colonnes.Count - 1) t.Colonnes.Move(i, i + 1);
    }

    [RelayCommand]
    private void AjouterLigneTotal()
    {
        if (Selection is { Type: TypeElement.Totaux } t) t.LignesTotaux.Add(new LigneTotal { Champ = "total.net", Libelle = "Total" });
    }

    [RelayCommand]
    private void RetirerLigneTotal(LigneTotal? l)
    {
        if (Selection is { Type: TypeElement.Totaux } t && l is not null) t.LignesTotaux.Remove(l);
    }

    [RelayCommand]
    private void MonterLigneTotal(LigneTotal? l)
    {
        if (Selection is not { Type: TypeElement.Totaux } t || l is null) return;
        var i = t.LignesTotaux.IndexOf(l);
        if (i > 0) t.LignesTotaux.Move(i, i - 1);
    }

    // ---------- Enregistrer, versions, gestion des modèles ----------

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null || Contenu is null) return;
        var legaux = Avertissements.Where(a => a.Legal).ToList();
        if (legaux.Count > 0 && !Dialogues.Confirmer(
                "Ce modèle ne montre pas tout ce que la loi demande sur une facture :\n\n" + string.Join("\n", legaux.Select(a => "• " + a.Message)) +
                "\n\nCliquez sur « Afficher » à côté de chaque avertissement pour corriger, ou sur « Oui » pour enregistrer quand même."))
            return;
        var r = await modeles.EnregistrerAsync(ModeleChoisi.Id, Contenu);
        if (!Verifier(r, $"Modèle enregistré (version {r.Valeur}). Les documents déjà imprimés gardent leur version.")) return;
        _enregistre = ModeleJson.Ecrire(Contenu);
        Modifie = false;
        await ChargerListeAsync(ModeleChoisi.Id);
        if (HistoriqueVisible) Versions = new ObservableCollection<VersionResume>(await modeles.HistoriqueAsync(ModeleChoisi.Id));
    });

    [RelayCommand]
    private void AbandonnerChangements()
    {
        if (!Modifie || !Dialogues.Confirmer("Abandonner les changements depuis le dernier enregistrement ?")) return;
        Restaurer(_enregistre);
        Instantane();
        Modifie = false;
    }

    [RelayCommand]
    private void OuvrirNouveau()
    {
        NouveauType = TypesModeles.FirstOrDefault(t => t.Valeur == TypeCourant) ?? TypesModeles[0];
        NouveauNom = $"{NouveauType.Libelle} — ";
        NouveauDepart = ModelesDepart.Classique;
        NouveauCouleur = Reglages.CouleurPrincipale;
        NouveauVisible = true;
    }

    [RelayCommand]
    private void FermerNouveau() => NouveauVisible = false;

    [RelayCommand]
    private Task Creer() => ExecuterAsync(async () =>
    {
        if (NouveauType is null) return;
        if (Modifie && !Dialogues.Confirmer("Le modèle ouvert a des changements non enregistrés. Les abandonner ?")) return;
        var r = await modeles.CreerAsync(NouveauNom, NouveauType.Valeur, NouveauDepart, NouveauCouleur);
        if (!Verifier(r, "Modèle créé depuis la galerie : modifiez-le puis enregistrez.")) return;
        NouveauVisible = false;
        Modifie = false;
        await ChargerListeAsync(r.Valeur);
    });

    [RelayCommand]
    private Task DupliquerModele() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null) return;
        if (Modifie && !Dialogues.Confirmer("La copie part du modèle enregistré : vos changements non enregistrés n'y seront pas. Continuer ?")) return;
        var r = await modeles.DupliquerAsync(ModeleChoisi.Id, ModeleChoisi.Nom + " (copie)");
        if (!Verifier(r, "Copie créée.")) return;
        Modifie = false;
        await ChargerListeAsync(r.Valeur);
    });

    [RelayCommand]
    private Task Renommer() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null || NomModele.Trim() == ModeleChoisi.Nom) return;
        if (Verifier(await modeles.RenommerAsync(ModeleChoisi.Id, NomModele), "Modèle renommé."))
            await ChargerListeAsync(ModeleChoisi.Id);
    });

    [RelayCommand]
    private Task ParDefaut() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null) return;
        if (Verifier(await modeles.DefinirParDefautAsync(ModeleChoisi.Id), $"« {ModeleChoisi.Nom} » est maintenant le modèle par défaut des {ModeleChoisi.TypeLibelle.ToLowerInvariant()}s."))
            await ChargerListeAsync(ModeleChoisi.Id);
    });

    [RelayCommand]
    private Task SupprimerModele() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null || !Dialogues.Confirmer($"Supprimer le modèle « {ModeleChoisi.Nom} » ? Les documents déjà imprimés avec lui se réimprimeront toujours à l'identique.")) return;
        if (!Verifier(await modeles.SupprimerAsync(ModeleChoisi.Id), "Modèle supprimé.")) return;
        Modifie = false;
        Contenu = null;
        await ChargerListeAsync(null);
    });

    [RelayCommand]
    private Task Reinitialiser() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null || !Dialogues.Confirmer($"Revenir au dessin d'origine « {ModeleChoisi.Depart} » ? L'ancien dessin reste dans l'historique des versions.")) return;
        var r = await modeles.ReinitialiserAsync(ModeleChoisi.Id);
        if (!Verifier(r, $"Dessin d'origine remis (version {r.Valeur}).")) return;
        Modifie = false;
        await OuvrirAsync(ModeleChoisi.Id);
        await ChargerListeAsync(ModeleChoisi.Id);
    });

    [RelayCommand]
    private Task Historique() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null) return;
        HistoriqueVisible = !HistoriqueVisible;
        if (HistoriqueVisible) Versions = new ObservableCollection<VersionResume>(await modeles.HistoriqueAsync(ModeleChoisi.Id));
    });

    [RelayCommand]
    private Task RestaurerVersion(VersionResume? v) => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null || v is null) return;
        if (!Dialogues.Confirmer($"Remettre la version {v.Numero} du {DateUtcVersLocale.Formater(v.CreeLeUtc)} ? Elle sera enregistrée comme nouvelle version.")) return;
        var r = await modeles.RestaurerVersionAsync(ModeleChoisi.Id, v.Numero);
        if (!Verifier(r, $"Version {v.Numero} remise en service (enregistrée comme version {r.Valeur}).")) return;
        Modifie = false;
        await OuvrirAsync(ModeleChoisi.Id);
        await ChargerListeAsync(ModeleChoisi.Id);
        Versions = new ObservableCollection<VersionResume>(await modeles.HistoriqueAsync(ModeleChoisi.Id));
        HistoriqueVisible = true;
    });

    [RelayCommand]
    private Task Exporter() => ExecuterAsync(async () =>
    {
        if (ModeleChoisi is null) return;
        if (Modifie) Succes("Attention : l'export prend le modèle enregistré, sans les changements en cours.");
        var r = await modeles.ExporterAsync(ModeleChoisi.Id);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        var nom = string.Concat(ModeleChoisi.Nom.Split(Path.GetInvalidFileNameChars())) + ModeleService.ExtensionFichier;
        var chemin = Dialogues.ChoisirDestination("Exporter le modèle", $"Modèle TruckParts (*{ModeleService.ExtensionFichier})|*{ModeleService.ExtensionFichier}", nom);
        if (chemin is null) return;
        await File.WriteAllTextAsync(chemin, r.Valeur);
        Succes($"Modèle exporté dans {chemin} (avec ses images). Importez ce fichier sur un autre poste.");
    });

    [RelayCommand]
    private Task Importer() => ExecuterAsync(async () =>
    {
        var chemin = Dialogues.ChoisirFichier("Importer un modèle", $"Modèle TruckParts (*{ModeleService.ExtensionFichier})|*{ModeleService.ExtensionFichier}");
        if (chemin is null) return;
        if (Modifie && !Dialogues.Confirmer("Le modèle ouvert a des changements non enregistrés. Les abandonner ?")) return;
        var r = await modeles.ImporterAsync(await File.ReadAllTextAsync(chemin));
        if (!Verifier(r, "Modèle importé.")) return;
        Modifie = false;
        await ChargerListeAsync(r.Valeur);
    });

    /// <summary>Aperçu avant impression avec l'exemple, comme le verra le vendeur (sans enregistrer).</summary>
    [RelayCommand]
    private void Apercu()
    {
        if (Contenu is null) return;
        var contenu = ModeleJson.Copier(Contenu);
        var donnees = DonneesImpression.Exemple(TypeCourant, _societe, LignesExemple);
        var choix = new ChoixApercu(NomModele + (Modifie ? " (non enregistré)" : ""), new ModelePourImpression(0, NomModele, contenu));
        ApercuA4.Afficher($"{NomModele} — exemple", [choix], 0, (c, imprimante) => impression.Construire(c.Modele.Contenu, donnees, imprimante, CalibrationA4),
            Reglages.ImprimanteA4, remarque: "Exemple : rien n'est enregistré ni numéroté.");
    }

    // ---------- Ticket 80 mm ----------

    partial void OnReglagesChanged(ModelesImpression value) => _ = ActualiserTicketAsync();

    [RelayCommand]
    private Task ActualiserTicket() => ExecuterAsync(ActualiserTicketAsync);

    private async Task ActualiserTicketAsync()
    {
        var contexte = await impression.ContexteAsync();
        ApercuTicket = ImpressionDocuments.Document(ExempleTicket(), contexte with { Modele = Reglages }, duplicata: false);
    }

    [RelayCommand]
    private Task EnregistrerReglages() => ExecuterAsync(async () =>
    {
        Reglages.ApresVente = ApresVente?.Valeur ?? "Apercu";
        if (!Verifier(await parametres.EnregistrerAsync(ClesParametres.ModelesImpression, Reglages), "Réglages enregistrés : ils s'appliquent aux prochaines impressions.")) return;
        var calibrage = CalibrationA4;
        Calibration.Imprimantes.RemoveAll(c => string.Equals(c.Imprimante, calibrage.Imprimante, StringComparison.OrdinalIgnoreCase));
        if (calibrage.DecalageX != 0 || calibrage.DecalageY != 0) Calibration.Imprimantes.Add(calibrage);
        Verifier(await parametres.EnregistrerAsync(ClesParametres.CalibrationImpression, Calibration), "Réglages et calibrage enregistrés : ils s'appliquent aux prochaines impressions.");
        await ActualiserTicketAsync();
    });

    /// <summary>Imprimante A4 changée : on montre son calibrage.</summary>
    public void ImprimanteA4Changee() => CalibrationA4 = CalibrationPour(Reglages.ImprimanteA4);

    private CalibrationImprimante CalibrationPour(string? imprimante)
    {
        var c = Calibration.Pour(imprimante);
        return new CalibrationImprimante { Imprimante = c.Imprimante, DecalageX = c.DecalageX, DecalageY = c.DecalageY };
    }

    /// <summary>Page de test : un cadre à 10 mm des bords et des règles, pour mesurer le décalage de l'imprimante.</summary>
    [RelayCommand]
    private void PageCalibrage()
    {
        var m = new ModeleContenu();
        m.Elements.Add(new ElementModele { Type = TypeElement.Rectangle, X = 10, Y = 10, Largeur = 190, Hauteur = 277, CouleurBordure = "#000000", EpaisseurBordure = 0.25 });
        for (var x = 20; x < 200; x += 10)
            m.Elements.Add(new ElementModele { Type = TypeElement.Ligne, X = x, Y = 10, Largeur = 0, Hauteur = x % 50 == 0 ? 6 : 3, EpaisseurBordure = 0.2 });
        for (var y = 20; y < 287; y += 10)
            m.Elements.Add(new ElementModele { Type = TypeElement.Ligne, X = 10, Y = y, Largeur = y % 50 == 0 ? 6 : 3, Hauteur = 0, EpaisseurBordure = 0.2 });
        m.Elements.Add(new ElementModele { Type = TypeElement.Ligne, X = 95, Y = 148.5, Largeur = 20, Hauteur = 0, EpaisseurBordure = 0.2 });
        m.Elements.Add(new ElementModele { Type = TypeElement.Ligne, X = 105, Y = 138.5, Largeur = 0, Hauteur = 20, EpaisseurBordure = 0.2 });
        m.Elements.Add(new ElementModele
        {
            Type = TypeElement.Texte, X = 25, Y = 40, Largeur = 160, Hauteur = 70, Taille = 11,
            Texte = "PAGE DE CALIBRAGE\n\nLe cadre doit être exactement à 10 mm de chaque bord de la feuille.\n" +
                    "Mesurez avec une règle : s'il est à 13 mm du bord gauche, mettez « −3 » en horizontal ; " +
                    "s'il est à 8 mm du bord du haut, mettez « 2 » en vertical. Enregistrez, puis imprimez de nouveau cette page pour vérifier.\n\n" +
                    $"Imprimante : {(string.IsNullOrWhiteSpace(Reglages.ImprimanteA4) ? "imprimante par défaut" : Reglages.ImprimanteA4)}\n" +
                    $"Décalage appliqué : {CalibrationA4.DecalageX:0.#} mm horizontal, {CalibrationA4.DecalageY:0.#} mm vertical",
        });
        var page = MiseEnPage.Composer(m, new DonneesImpression());
        var document = RenduModele.Document(page, _ => null, CalibrationA4);
        try
        {
            RenduModele.Imprimer(document, "Page de calibrage", Reglages.ImprimanteA4, demander: true);
        }
        catch (Exception ex) when (ex is System.Printing.PrintSystemException or InvalidOperationException)
        {
            Erreur($"Impression impossible : {ex.Message}");
        }
    }

    private static DocumentDetail ExempleTicket()
    {
        var lignes = new List<LigneDetail>
        {
            new(1, 1, "FH-001", "Filtre à huile", "7420541379", "CPT-01-3", 2, 1_250, 0, 0, 2_500, 0, true),
            new(2, 2, "EMB-430", "Kit d'embrayage Ø430", "5001866352", "A-03-2-05", 1, 72_000, 5, 8_000, 68_400, 0, true),
        };
        var net = lignes.Sum(l => l.Total) + 8_000;
        return new DocumentDetail(0, TypeDocument.Ticket, StatutDocument.Valide, $"TK-{DateTime.Today.Year}-00042", DateTime.UtcNow, 0,
            "Garage Nour", null, null, false, "karim", true, null, null, null, null, null, [], 74_500, 3_600, 8_000, net, 1, net, lignes,
            [new PaiementDetail("RG-0001", DateTime.UtcNow, ModePaiement.Especes, net, 1, null, null)], 0, null);
    }
}
