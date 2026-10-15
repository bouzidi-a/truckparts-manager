namespace TruckParts.Domain.Impression;

/// <summary>Documents A4 qui ont des modèles dessinés par le gérant (docs/11 §6).</summary>
public enum TypeModele
{
    Facture,
    BonLivraison,
    Devis,
    Proforma,
    Avoir,
    Releve,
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
    public List<ElementModele> Elements { get; set; } = [];
}

/// <summary>Réglages de la feuille (docs/11 §7).</summary>
public sealed class PageModele
{
    public double MargeHaut { get; set; } = 10;
    public double MargeBas { get; set; } = 10;
    public double MargeGauche { get; set; } = 10;
    public double MargeDroite { get; set; } = 10;

    /// <summary>Police et taille (points) des éléments qui n'en précisent pas.</summary>
    public string Police { get; set; } = "Segoe UI";
    public double TaillePolice { get; set; } = 9;
    public string Couleur { get; set; } = "#1C1F24";

    /// <summary>
    /// Papier à en-tête déjà imprimé : les éléments marqués « pré-imprimé » (logo, nom, cadres) se voient dans l'éditeur
    /// mais ne sont pas envoyés à l'imprimante, ni le fond de page.
    /// </summary>
    public bool PapierPreImprime { get; set; }

    /// <summary>Image A4 entière derrière tout (papier à en-tête scanné), fichier du dossier Images.</summary>
    public string? FondDePage { get; set; }
    public double OpaciteFond { get; set; } = 1;

    /// <summary>Texte en filigrane (ex. « PROFORMA ») ; « DUPLICATA » s'y ajoute tout seul à la réimpression.</summary>
    public string Filigrane { get; set; } = "";
    public string CouleurFiligrane { get; set; } = "#000000";
    public double OpaciteFiligrane { get; set; } = 0.08;
    public double TailleFiligrane { get; set; } = 90;
}

/// <summary>Colonne du tableau des lignes.</summary>
public sealed class ColonneTableau
{
    /// <summary>Champ de la ligne : numero, code, designation, reference, marque, quantite, unite, prix, remise, montant, emplacement…</summary>
    public string Champ { get; set; } = "";
    public string Titre { get; set; } = "";

    /// <summary>Largeur en mm ; si la somme ne fait pas la largeur du tableau, les colonnes sont agrandies ou réduites ensemble.</summary>
    public double Largeur { get; set; } = 20;
    public AlignementTexte Alignement { get; set; } = AlignementTexte.Gauche;

    /// <summary>Colonne affichée seulement si cette variable a une valeur (ex. « lignes.remise »). Vide = toujours.</summary>
    public string? Condition { get; set; }

    public ColonneTableau Copier() => (ColonneTableau)MemberwiseClone();
}

/// <summary>Ligne du bloc des totaux.</summary>
public sealed class LigneTotal
{
    /// <summary>Variable du montant : total.brut, total.remise, total.net, total.paye, total.reste…</summary>
    public string Champ { get; set; } = "";

    /// <summary>Libellé ; peut contenir des variables.</summary>
    public string Libelle { get; set; } = "";

    /// <summary>Ligne mise en valeur (plus grande, en gras, trait au-dessus) : le net à payer.</summary>
    public bool Fort { get; set; }

    /// <summary>Cachée quand le montant vaut zéro.</summary>
    public bool SiNonNul { get; set; }
    public string? Condition { get; set; }
    public bool Visible { get; set; } = true;

    public LigneTotal Copier() => (LigneTotal)MemberwiseClone();
}

/// <summary>
/// Un élément posé sur la page. Une seule classe pour tous les types (plus simple à enregistrer et à éditer) :
/// seules les propriétés utiles à son type sont lues.
/// </summary>
public sealed class ElementModele
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public TypeElement Type { get; set; }

    /// <summary>Nom affiché dans la liste des calques.</summary>
    public string Nom { get; set; } = "";

    // Position et taille en mm depuis le coin haut-gauche de la feuille.
    public double X { get; set; }
    public double Y { get; set; }
    public double Largeur { get; set; } = 50;
    public double Hauteur { get; set; } = 8;

    /// <summary>0 ou 90 degrés (texte vertical dans une marge).</summary>
    public int Rotation { get; set; }

    public VisibilitePage Visibilite { get; set; } = VisibilitePage.ToutesLesPages;
    public bool Verrouille { get; set; }
    public bool Masque { get; set; }

    /// <summary>Déjà imprimé sur le papier à en-tête : pas envoyé à l'imprimante en mode « papier pré-imprimé ».</summary>
    public bool Preimprime { get; set; }

    /// <summary>Élément affiché seulement si cette variable a une valeur (ex. « document.chiffre », « magasin.logo »). Vide = toujours.</summary>
    public string? Condition { get; set; }

    // ----- Texte -----
    public string Texte { get; set; } = "";

    /// <summary>Supprime les lignes dont toutes les variables sont vides (pas de « Tél. : » sans numéro).</summary>
    public bool MasquerLignesVides { get; set; } = true;

    /// <summary>Police ; vide = celle de la page.</summary>
    public string? Police { get; set; }

    /// <summary>Taille en points ; 0 = celle de la page.</summary>
    public double Taille { get; set; }
    public bool Gras { get; set; }
    public bool Italique { get; set; }
    public bool Souligne { get; set; }

    /// <summary>Couleur du texte (ou du trait pour une ligne) ; vide = celle de la page.</summary>
    public string? Couleur { get; set; }
    public AlignementTexte Alignement { get; set; } = AlignementTexte.Gauche;
    public AlignementVertical AlignementVertical { get; set; } = AlignementVertical.Haut;

    /// <summary>Écriture de droite à gauche (arabe).</summary>
    public bool DroiteAGauche { get; set; }

    /// <summary>Espace entre le cadre et le texte, en mm.</summary>
    public double Marge { get; set; }

    // ----- Cadre et fond (texte, rectangle, ellipse, tableau, totaux) -----
    public string? Fond { get; set; }
    public string? CouleurBordure { get; set; }

    /// <summary>Épaisseur du cadre ou du trait en mm (0 = pas de cadre).</summary>
    public double EpaisseurBordure { get; set; }
    public double RayonCoins { get; set; }

    /// <summary>De 0 (invisible) à 1 (opaque).</summary>
    public double Opacite { get; set; } = 1;

    // ----- Image -----

    /// <summary>Fichier du dossier Images, ou « {magasin.logo} » pour le logo de la fiche Société.</summary>
    public string? Fichier { get; set; }
    public bool ConserverProportions { get; set; } = true;

    // ----- Code-barres et QR -----
    public string ValeurCode { get; set; } = "{document.numero}";

    // ----- Tableau des lignes -----
    public List<ColonneTableau> Colonnes { get; set; } = [];
    public double HauteurLigne { get; set; } = 6;
    public double HauteurEntete { get; set; } = 7;
    public string? FondEntete { get; set; }
    public string? CouleurEntete { get; set; }
    public bool GrasEntete { get; set; } = true;
    public BorduresTableau Bordures { get; set; } = BorduresTableau.Horizontales;
    public string CouleurTraits { get; set; } = "#C8CDD3";

    /// <summary>Fond d'une ligne sur deux ; vide = aucun.</summary>
    public string? FondAlterne { get; set; }

    /// <summary>Nombre maximal de lignes par page (0 = autant que la hauteur le permet).</summary>
    public int MaxLignesParPage { get; set; }

    /// <summary>Haut du tableau sur les pages suivantes, en mm ; vide = même position que sur la première page.</summary>
    public double? YSuite { get; set; }

    /// <summary>Sous-total « À reporter » en bas de chaque page et « Report » en haut de la suivante.</summary>
    public bool Report { get; set; }
    public string TexteAReporter { get; set; } = "À reporter";
    public string TexteReport { get; set; } = "Report";

    /// <summary>Petite ligne sous une pièce consignée ; variables de la ligne : {code}, {consigne}, {quantite}.</summary>
    public string TexteConsigne { get; set; } = "+ consigne {code} : {consigne} DA × {quantite} (remboursée au retour de l'ancienne pièce)";

    // ----- Totaux -----
    public List<LigneTotal> LignesTotaux { get; set; } = [];

    /// <summary>Texte après chaque montant (« DA »).</summary>
    public string Suffixe { get; set; } = " DA";

    public ElementModele Copier()
    {
        var copie = (ElementModele)MemberwiseClone();
        copie.Id = Guid.NewGuid().ToString("N")[..12];
        copie.Colonnes = Colonnes.Select(c => c.Copier()).ToList();
        copie.LignesTotaux = LignesTotaux.Select(l => l.Copier()).ToList();
        return copie;
    }
}
