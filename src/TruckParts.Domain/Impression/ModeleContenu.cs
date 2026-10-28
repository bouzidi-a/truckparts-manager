using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TruckParts.Domain.Impression;

/// <summary>Prévient l'éditeur quand une propriété change (le dessin et le panneau des propriétés restent à jour).</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T champ, T valeur, [CallerMemberName] string? nom = null)
    {
        if (EqualityComparer<T>.Default.Equals(champ, valeur)) return false;
        champ = valeur;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nom));
        return true;
    }

    /// <summary>Copie superficielle, sans les abonnés de l'original.</summary>
    protected T Cloner<T>() where T : Observable
    {
        var copie = (T)MemberwiseClone();
        copie.PropertyChanged = null;
        return copie;
    }
}

/// <summary>Documents A4 qui ont des modèles dessinés par le gérant (docs/11 §6).</summary>
public enum TypeModele
{
    Facture,
    BonLivraison,
    Devis,
    Proforma,
    Avoir,
    Releve,
    BonCommande,
    BonReception,
    RetourFournisseur,
    BonSortie,
    CommandeClient,
    FactureAcompte,
    CertificatGarantie,
    LettreRelance,
    BonTransfert,
}

public enum TypeElement
{
    /// <summary>Texte fixe et/ou variables entre accolades ({client.nom}).</summary>
    Texte,

    /// <summary>Image : le logo du magasin, un cachet, une signature, une photo.</summary>
    Image,
    Rectangle,
    Ellipse,

    /// <summary>Trait du coin haut-gauche au coin bas-droit de sa zone (hauteur 0 = horizontal, largeur 0 = vertical).</summary>
    Ligne,

    /// <summary>Tableau des lignes du document ; continue sur les pages suivantes.</summary>
    Tableau,
    Totaux,
    CodeBarres,
    CodeQr,
}

public enum VisibilitePage
{
    ToutesLesPages,
    PremierePage,
    DernierePage,

    /// <summary>Toutes sauf la première (ex. rappel du numéro en haut des pages suivantes).</summary>
    PagesSuivantes,
}

public enum AlignementTexte
{
    Gauche,
    Centre,
    Droite,
    Justifie,
}

public enum AlignementVertical
{
    Haut,
    Milieu,
    Bas,
}

public enum BorduresTableau
{
    Aucune,

    /// <summary>Un trait sous chaque ligne.</summary>
    Horizontales,

    /// <summary>Cadre autour du tableau et entre les colonnes.</summary>
    Grille,

    /// <summary>Cadre autour du tableau seulement.</summary>
    Cadre,
}

/// <summary>
/// Contenu complet d'un modèle (une version) : réglages de page et éléments posés sur la feuille A4, en millimètres.
/// Enregistré en JSON dans <c>ModeleVersion.Contenu</c> ; un document imprimé garde la version utilisée (docs/11 §9).
/// </summary>
public sealed class ModeleContenu
{
    public const double LargeurA4 = 210;
    public const double HauteurA4 = 297;

    /// <summary>Format du JSON, pour faire évoluer le modèle sans casser les anciennes versions.</summary>
    public int Format { get; set; } = 1;
    public PageModele Page { get; set; } = new();

    /// <summary>Éléments du fond vers le dessus : le dernier est dessiné par-dessus les autres (calques).</summary>
    public ObservableCollection<ElementModele> Elements { get; set; } = [];
}

/// <summary>Réglages de la feuille (docs/11 §7).</summary>
public sealed class PageModele : Observable
{
    private double _margeHaut = 10;
    public double MargeHaut { get => _margeHaut; set => Set(ref _margeHaut, value); }
    private double _margeBas = 10;
    public double MargeBas { get => _margeBas; set => Set(ref _margeBas, value); }
    private double _margeGauche = 10;
    public double MargeGauche { get => _margeGauche; set => Set(ref _margeGauche, value); }
    private double _margeDroite = 10;
    public double MargeDroite { get => _margeDroite; set => Set(ref _margeDroite, value); }

    private string _police = "Segoe UI";
    /// <summary>Police et taille (points) des éléments qui n'en précisent pas.</summary>
    public string Police { get => _police; set => Set(ref _police, value); }
    private double _taillePolice = 9;
    public double TaillePolice { get => _taillePolice; set => Set(ref _taillePolice, value); }
    private string _couleur = "#1C1F24";
    public string Couleur { get => _couleur; set => Set(ref _couleur, value); }

    private bool _papierPreImprime;
    /// <summary>
    /// Papier à en-tête déjà imprimé : les éléments marqués « pré-imprimé » (logo, nom, cadres) se voient dans l'éditeur
    /// mais ne sont pas envoyés à l'imprimante, ni le fond de page.
    /// </summary>
    public bool PapierPreImprime { get => _papierPreImprime; set => Set(ref _papierPreImprime, value); }

    private string? _fondDePage;
    /// <summary>Image A4 entière derrière tout (papier à en-tête scanné), fichier du dossier Images.</summary>
    public string? FondDePage { get => _fondDePage; set => Set(ref _fondDePage, value); }
    private double _opaciteFond = 1;
    public double OpaciteFond { get => _opaciteFond; set => Set(ref _opaciteFond, value); }

    private string _filigrane = "";
    /// <summary>Texte en filigrane (ex. « PROFORMA ») ; « DUPLICATA » s'y ajoute tout seul à la réimpression.</summary>
    public string Filigrane { get => _filigrane; set => Set(ref _filigrane, value); }
    private string _couleurFiligrane = "#000000";
    public string CouleurFiligrane { get => _couleurFiligrane; set => Set(ref _couleurFiligrane, value); }
    private double _opaciteFiligrane = 0.08;
    public double OpaciteFiligrane { get => _opaciteFiligrane; set => Set(ref _opaciteFiligrane, value); }
    private double _tailleFiligrane = 90;
    public double TailleFiligrane { get => _tailleFiligrane; set => Set(ref _tailleFiligrane, value); }
}

/// <summary>Colonne du tableau des lignes.</summary>
public sealed class ColonneTableau : Observable
{
    private string _champ = "";
    /// <summary>Champ de la ligne : numero, code, designation, reference, marque, quantite, unite, prix, remise, montant, emplacement…</summary>
    public string Champ { get => _champ; set => Set(ref _champ, value); }
    private string _titre = "";
    public string Titre { get => _titre; set => Set(ref _titre, value); }

    private double _largeur = 20;
    /// <summary>Largeur en mm ; si la somme ne fait pas la largeur du tableau, les colonnes sont agrandies ou réduites ensemble.</summary>
    public double Largeur { get => _largeur; set => Set(ref _largeur, value); }
    private AlignementTexte _alignement = AlignementTexte.Gauche;
    public AlignementTexte Alignement { get => _alignement; set => Set(ref _alignement, value); }

    private string? _condition;
    /// <summary>Colonne affichée seulement si cette variable a une valeur (ex. « lignes.remise »). Vide = toujours.</summary>
    public string? Condition { get => _condition; set => Set(ref _condition, value); }

    public ColonneTableau Copier() => Cloner<ColonneTableau>();
}

/// <summary>Ligne du bloc des totaux.</summary>
public sealed class LigneTotal : Observable
{
    private string _champ = "";
    /// <summary>Variable du montant : total.brut, total.remise, total.net, total.paye, total.reste…</summary>
    public string Champ { get => _champ; set => Set(ref _champ, value); }

    private string _libelle = "";
    /// <summary>Libellé ; peut contenir des variables.</summary>
    public string Libelle { get => _libelle; set => Set(ref _libelle, value); }

    private bool _fort;
    /// <summary>Ligne mise en valeur (plus grande, en gras, trait au-dessus) : le net à payer.</summary>
    public bool Fort { get => _fort; set => Set(ref _fort, value); }

    private bool _siNonNul;
    /// <summary>Cachée quand le montant vaut zéro.</summary>
    public bool SiNonNul { get => _siNonNul; set => Set(ref _siNonNul, value); }
    private string? _condition;
    public string? Condition { get => _condition; set => Set(ref _condition, value); }
    private bool _visible = true;
    public bool Visible { get => _visible; set => Set(ref _visible, value); }

    public LigneTotal Copier() => Cloner<LigneTotal>();
}

/// <summary>
/// Un élément posé sur la page. Une seule classe pour tous les types (plus simple à enregistrer et à éditer) :
/// seules les propriétés utiles à son type sont lues.
/// </summary>
public sealed class ElementModele : Observable
{
    private string _id = Guid.NewGuid().ToString("N")[..12];
    public string Id { get => _id; set => Set(ref _id, value); }
    private TypeElement _type;
    public TypeElement Type { get => _type; set => Set(ref _type, value); }

    private string _nom = "";
    /// <summary>Nom affiché dans la liste des calques.</summary>
    public string Nom { get => _nom; set => Set(ref _nom, value); }

    // Position et taille en mm depuis le coin haut-gauche de la feuille.
    private double _x;
    public double X { get => _x; set => Set(ref _x, value); }
    private double _y;
    public double Y { get => _y; set => Set(ref _y, value); }
    private double _largeur = 50;
    public double Largeur { get => _largeur; set => Set(ref _largeur, value); }
    private double _hauteur = 8;
    public double Hauteur { get => _hauteur; set => Set(ref _hauteur, value); }

    private int _rotation;
    /// <summary>0 ou 90 degrés (texte vertical dans une marge).</summary>
    public int Rotation { get => _rotation; set => Set(ref _rotation, value); }

    private VisibilitePage _visibilite = VisibilitePage.ToutesLesPages;
    public VisibilitePage Visibilite { get => _visibilite; set => Set(ref _visibilite, value); }
    private bool _verrouille;
    public bool Verrouille { get => _verrouille; set => Set(ref _verrouille, value); }
    private bool _masque;
    public bool Masque { get => _masque; set => Set(ref _masque, value); }

    private bool _preimprime;
    /// <summary>Déjà imprimé sur le papier à en-tête : pas envoyé à l'imprimante en mode « papier pré-imprimé ».</summary>
    public bool Preimprime { get => _preimprime; set => Set(ref _preimprime, value); }

    private string? _condition;
    /// <summary>Élément affiché seulement si cette variable a une valeur (ex. « document.chiffre », « magasin.logo »). Vide = toujours.</summary>
    public string? Condition { get => _condition; set => Set(ref _condition, value); }

    // ----- Texte -----
    private string _texte = "";
    public string Texte { get => _texte; set => Set(ref _texte, value); }

    private bool _masquerLignesVides = true;
    /// <summary>Supprime les lignes dont toutes les variables sont vides (pas de « Tél. : » sans numéro).</summary>
    public bool MasquerLignesVides { get => _masquerLignesVides; set => Set(ref _masquerLignesVides, value); }
    private bool _ajusterTaille;
    /// <summary>Texte sur une ligne, réduit tout seul s'il est trop long pour son cadre (nom du magasin, titre).</summary>
    public bool AjusterTaille { get => _ajusterTaille; set => Set(ref _ajusterTaille, value); }

    private string? _police;
    /// <summary>Police ; vide = celle de la page.</summary>
    public string? Police { get => _police; set => Set(ref _police, value); }

    private double _taille;
    /// <summary>Taille en points ; 0 = celle de la page.</summary>
    public double Taille { get => _taille; set => Set(ref _taille, value); }
    private bool _gras;
    public bool Gras { get => _gras; set => Set(ref _gras, value); }
    private bool _italique;
    public bool Italique { get => _italique; set => Set(ref _italique, value); }
    private bool _souligne;
    public bool Souligne { get => _souligne; set => Set(ref _souligne, value); }

    private string? _couleur;
    /// <summary>Couleur du texte (ou du trait pour une ligne) ; vide = celle de la page.</summary>
    public string? Couleur { get => _couleur; set => Set(ref _couleur, value); }
    private AlignementTexte _alignement = AlignementTexte.Gauche;
    public AlignementTexte Alignement { get => _alignement; set => Set(ref _alignement, value); }
    private AlignementVertical _alignementVertical = AlignementVertical.Haut;
    public AlignementVertical AlignementVertical { get => _alignementVertical; set => Set(ref _alignementVertical, value); }

    private bool _droiteAGauche;
    /// <summary>Écriture de droite à gauche (arabe).</summary>
    public bool DroiteAGauche { get => _droiteAGauche; set => Set(ref _droiteAGauche, value); }

    private double _marge;
    /// <summary>Espace entre le cadre et le texte, en mm.</summary>
    public double Marge { get => _marge; set => Set(ref _marge, value); }

    // ----- Cadre et fond (texte, rectangle, ellipse, tableau, totaux) -----
    private string? _fond;
    public string? Fond { get => _fond; set => Set(ref _fond, value); }
    private string? _couleurBordure;
    public string? CouleurBordure { get => _couleurBordure; set => Set(ref _couleurBordure, value); }

    private double _epaisseurBordure;
    /// <summary>Épaisseur du cadre ou du trait en mm (0 = pas de cadre).</summary>
    public double EpaisseurBordure { get => _epaisseurBordure; set => Set(ref _epaisseurBordure, value); }
    private double _rayonCoins;
    public double RayonCoins { get => _rayonCoins; set => Set(ref _rayonCoins, value); }

    private double _opacite = 1;
    /// <summary>De 0 (invisible) à 1 (opaque).</summary>
    public double Opacite { get => _opacite; set => Set(ref _opacite, value); }

    // ----- Image -----

    private string? _fichier;
    /// <summary>Fichier du dossier Images, ou « {magasin.logo} » pour le logo de la fiche Société.</summary>
    public string? Fichier { get => _fichier; set => Set(ref _fichier, value); }
    private bool _conserverProportions = true;
    public bool ConserverProportions { get => _conserverProportions; set => Set(ref _conserverProportions, value); }

    // ----- Code-barres et QR -----
    private string _valeurCode = "{document.numero}";
    public string ValeurCode { get => _valeurCode; set => Set(ref _valeurCode, value); }

    // ----- Tableau des lignes -----
    public ObservableCollection<ColonneTableau> Colonnes { get; set; } = [];
    private double _hauteurLigne = 6;
    public double HauteurLigne { get => _hauteurLigne; set => Set(ref _hauteurLigne, value); }
    private double _hauteurEntete = 7;
    public double HauteurEntete { get => _hauteurEntete; set => Set(ref _hauteurEntete, value); }
    private string? _fondEntete;
    public string? FondEntete { get => _fondEntete; set => Set(ref _fondEntete, value); }
    private string? _couleurEntete;
    public string? CouleurEntete { get => _couleurEntete; set => Set(ref _couleurEntete, value); }
    private bool _grasEntete = true;
    public bool GrasEntete { get => _grasEntete; set => Set(ref _grasEntete, value); }
    private BorduresTableau _bordures = BorduresTableau.Horizontales;
    public BorduresTableau Bordures { get => _bordures; set => Set(ref _bordures, value); }
    private string _couleurTraits = "#C8CDD3";
    public string CouleurTraits { get => _couleurTraits; set => Set(ref _couleurTraits, value); }

    private string? _fondAlterne;
    /// <summary>Fond d'une ligne sur deux ; vide = aucun.</summary>
    public string? FondAlterne { get => _fondAlterne; set => Set(ref _fondAlterne, value); }

    private int _maxLignesParPage;
    /// <summary>Nombre maximal de lignes par page (0 = autant que la hauteur le permet).</summary>
    public int MaxLignesParPage { get => _maxLignesParPage; set => Set(ref _maxLignesParPage, value); }

    private double? _ySuite;
    /// <summary>Haut du tableau sur les pages suivantes, en mm ; vide = même position que sur la première page.</summary>
    public double? YSuite { get => _ySuite; set => Set(ref _ySuite, value); }

    private bool _report;
    /// <summary>Sous-total « À reporter » en bas de chaque page et « Report » en haut de la suivante.</summary>
    public bool Report { get => _report; set => Set(ref _report, value); }
    private string _texteAReporter = "À reporter";
    public string TexteAReporter { get => _texteAReporter; set => Set(ref _texteAReporter, value); }
    private string _texteReport = "Report";
    public string TexteReport { get => _texteReport; set => Set(ref _texteReport, value); }

    /// <summary>Texte d'origine des modèles enregistrés avant la v0.14 : remplacé à l'impression par le texte actuel.</summary>
    public const string AncienTexteConsigne = "+ consigne {code} : {consigne} DA × {quantite} (remboursée au retour de l'ancienne pièce)";
    public const string TexteConsigneParDefaut = "Consigne {consigne} DA × {quantite}, rendue au retour de l'ancienne pièce";

    private string _texteConsigne = TexteConsigneParDefaut;
    /// <summary>Petite ligne sous une pièce consignée ; variables de la ligne : {code}, {consigne}, {quantite}.</summary>
    public string TexteConsigne { get => _texteConsigne; set => Set(ref _texteConsigne, value); }

    // ----- Totaux -----
    public ObservableCollection<LigneTotal> LignesTotaux { get; set; } = [];

    private string _suffixe = " DA";
    /// <summary>Texte après chaque montant (« DA »).</summary>
    public string Suffixe { get => _suffixe; set => Set(ref _suffixe, value); }

    public ElementModele Copier()
    {
        var copie = Cloner<ElementModele>();
        copie.Id = Guid.NewGuid().ToString("N")[..12];
        copie.Colonnes = new ObservableCollection<ColonneTableau>(Colonnes.Select(c => c.Copier()));
        copie.LignesTotaux = new ObservableCollection<LigneTotal>(LignesTotaux.Select(l => l.Copier()));
        return copie;
    }
}
