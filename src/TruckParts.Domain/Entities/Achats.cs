namespace TruckParts.Domain.Entities;

/// <summary>Documents d'achat et de stock de l'étape 5 (docs/08 §3.17–3.21). Le préfixe est dans <see cref="TypesAchat"/>.</summary>
public enum TypeAchat
{
    /// <summary>Bon de commande fournisseur (BCF) : sans effet sur le stock ni le solde.</summary>
    Commande,

    /// <summary>Bon de réception (BR) : entrée en stock au coût de revient, le magasin doit le montant au fournisseur.</summary>
    Reception,

    /// <summary>
    /// Facture fournisseur (FF) : reprend des réceptions (sans double effet), ou facture directe sans réception
    /// (entrée en stock et dette, comme une réception).
    /// </summary>
    Facture,

    /// <summary>Bon de retour fournisseur (BRF) : pièces défectueuses ou anciennes pièces (consignes) renvoyées ; le fournisseur nous doit.</summary>
    Retour,

    /// <summary>Bon de sortie (BS) : sortie de stock sans vente (casse, perte, usage interne, échantillon).</summary>
    Sortie,
}

public enum StatutAchat
{
    Brouillon,
    Valide,

    /// <summary>Commande abandonnée (ou brouillon supprimé).</summary>
    Annule,
}

/// <summary>Un document d'achat : en-tête, fournisseur, totaux en DA, lignes et frais d'approche.</summary>
public class DocumentAchat
{
    public int Id { get; set; }
    public TypeAchat Type { get; set; }
    public StatutAchat Statut { get; set; } = StatutAchat.Brouillon;

    /// <summary>Numéro sans trou (BR-2026-00001), donné à la validation.</summary>
    public string? Numero { get; set; }
    public DateTime CreeLeUtc { get; set; }
    public DateTime? DateUtc { get; set; }

    /// <summary>Vide seulement pour un bon de sortie.</summary>
    public int? FournisseurId { get; set; }
    public Fournisseur? Fournisseur { get; set; }
    public string FournisseurNom { get; set; } = "";

    /// <summary>Numéro du document du fournisseur (son BL, sa facture), pour le retrouver.</summary>
    public string? ReferenceFournisseur { get; set; }

    /// <summary>Réception : la commande qu'elle livre (réception partielle possible).</summary>
    public int? CommandeId { get; set; }

    /// <summary>Réception : la facture fournisseur qui l'a reprise (une seule fois).</summary>
    public int? FactureId { get; set; }

    /// <summary>Commande close : ce qui n'est pas arrivé ne l'attend plus.</summary>
    public bool Cloturee { get; set; }

    public DateTime? DateEcheanceUtc { get; set; }
    public DateTime? DateLivraisonPrevueUtc { get; set; }

    /// <summary>Devise des prix des lignes (DA, EUR…) et taux en DA pour une unité.</summary>
    public string Devise { get; set; } = "DA";
    public decimal TauxChange { get; set; } = 1;

    /// <summary>Marchandise en DA (lignes après remise × taux).</summary>
    public decimal TotalMarchandise { get; set; }

    /// <summary>Frais d'approche en DA (transport, douane…), répartis sur le coût des lignes.</summary>
    public decimal TotalFrais { get; set; }

    /// <summary>Frais payés au fournisseur lui-même (inclus dans ce qu'on lui doit).</summary>
    public decimal FraisFournisseur { get; set; }

    /// <summary>Ce que le document fait sur le compte du fournisseur, en DA.</summary>
    public decimal Montant { get; set; }

    /// <summary>+1 : on doit le montant au fournisseur ; −1 : il nous le doit (retour) ; 0 : sans effet (commande, facture de réceptions, sortie).</summary>
    public int SensSolde { get; set; }

    /// <summary>Vrai si la validation a fait entrer ou sortir du stock.</summary>
    public bool MouvementeStock { get; set; }

    /// <summary>Facture fournisseur : le montant écrit sur la facture reçue (pour voir un écart avec les réceptions).</summary>
    public decimal? MontantFacture { get; set; }

    /// <summary>Bon de sortie : casse, perte, usage interne… ; retour : défectueux, garantie, consigne.</summary>
    public string? Motif { get; set; }
    public string? Note { get; set; }

    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public int NombreImpressions { get; set; }
    public int? ModeleVersionId { get; set; }

    public List<LigneAchat> Lignes { get; set; } = [];
    public List<FraisApproche> Frais { get; set; } = [];
}

public class LigneAchat
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public int Ordre { get; set; }
    public int? ArticleId { get; set; }
    public string Code { get; set; } = "";
    public string Designation { get; set; } = "";

    /// <summary>Référence de la pièce chez le fournisseur (imprimée sur la commande).</summary>
    public string? ReferenceFournisseur { get; set; }
    public decimal Quantite { get; set; }

    /// <summary>Prix unitaire dans la devise du document, avant remise.</summary>
    public decimal PrixUnitaire { get; set; }
    public decimal RemisePct { get; set; }

    /// <summary>Quantité × prix − remise, en DA (taux de change appliqué).</summary>
    public decimal Total { get; set; }

    /// <summary>Part des frais d'approche de la ligne, en DA.</summary>
    public decimal Frais { get; set; }

    /// <summary>Coût de revient d'une unité en DA (prix net × taux + frais / quantité) : il fait le PMP.</summary>
    public decimal CoutUnitaire { get; set; }
    public decimal PoidsUnitaireKg { get; set; }

    /// <summary>Réception : où ranger la pièce (code imprimé sur l'étiquette).</summary>
    public string? Emplacement { get; set; }

    /// <summary>Réception : la ligne de commande livrée.</summary>
    public int? LigneCommandeId { get; set; }

    /// <summary>Retour : faux pour une ancienne pièce (consigne) qui n'est pas dans le stock.</summary>
    public bool MouvementeStock { get; set; } = true;
}

public enum TypeFrais
{
    Transport,
    Douane,
    Transitaire,
    Banque,
    Autre,
}

public enum RepartitionFrais
{
    /// <summary>Au prorata de la valeur des lignes (le plus courant).</summary>
    Valeur,

    /// <summary>Au prorata du poids (transport de pièces lourdes).</summary>
    Poids,

    /// <summary>Au prorata des quantités.</summary>
    Quantite,
}

/// <summary>Frais d'une réception d'import (docs/03 M3) : ajoutés au coût de revient des lignes.</summary>
public class FraisApproche
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public TypeFrais Type { get; set; }
    public string? Libelle { get; set; }

    /// <summary>En DA.</summary>
    public decimal Montant { get; set; }
    public RepartitionFrais Repartition { get; set; }

    /// <summary>Payé au fournisseur lui-même (sinon à un transporteur, à la douane… : hors de son compte).</summary>
    public bool PayeAuFournisseur { get; set; }
}

/// <summary>Argent payé à un fournisseur (règlement) ou rendu par lui (remboursement d'un retour).</summary>
public class ReglementFournisseur
{
    public int Id { get; set; }
    public string Numero { get; set; } = "";
    public DateTime DateUtc { get; set; }
    public int FournisseurId { get; set; }
    public Fournisseur Fournisseur { get; set; } = null!;

    /// <summary>+1 : le magasin paie ; −1 : le fournisseur rembourse.</summary>
    public int Sens { get; set; } = 1;
    public ModePaiement Mode { get; set; }
    public decimal Montant { get; set; }
    public string? NumeroCheque { get; set; }
    public string? Banque { get; set; }

    /// <summary>Chèque à date (échéancier).</summary>
    public DateTime? DateEcheanceUtc { get; set; }
    public int? SessionCaisseId { get; set; }
    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public string? Note { get; set; }
    public List<AffectationReglementFournisseur> Affectations { get; set; } = [];
}

public class AffectationReglementFournisseur
{
    public int Id { get; set; }
    public int ReglementId { get; set; }
    public int DocumentId { get; set; }
    public DocumentAchat Document { get; set; } = null!;
    public decimal Montant { get; set; }
}

/// <summary>Préfixes et règles fixes de chaque document d'achat.</summary>
public static class TypesAchat
{
    public static string Prefixe(TypeAchat type) => type switch
    {
        TypeAchat.Commande => "BCF",
        TypeAchat.Reception => "BR",
        TypeAchat.Facture => "FF",
        TypeAchat.Retour => "BRF",
        TypeAchat.Sortie => "BS",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public const string PrefixeReglement = "RF";

    public static string Libelle(TypeAchat type) => type switch
    {
        TypeAchat.Commande => "Bon de commande",
        TypeAchat.Reception => "Bon de réception",
        TypeAchat.Facture => "Facture fournisseur",
        TypeAchat.Retour => "Retour fournisseur",
        TypeAchat.Sortie => "Bon de sortie",
        _ => type.ToString(),
    };

    public static string Statut(StatutAchat statut) => statut switch
    {
        StatutAchat.Brouillon => "Brouillon",
        StatutAchat.Valide => "Validé",
        StatutAchat.Annule => "Annulé",
        _ => statut.ToString(),
    };

    public static string Frais(TypeFrais type) => type switch
    {
        TypeFrais.Transport => "Transport",
        TypeFrais.Douane => "Douane",
        TypeFrais.Transitaire => "Transitaire",
        TypeFrais.Banque => "Frais bancaires",
        _ => "Autre",
    };

    /// <summary>Motifs proposés pour un bon de sortie (docs/08 §3.21).</summary>
    public static IReadOnlyList<string> MotifsSortie { get; } = ["Casse", "Perte", "Usage interne (camion du magasin)", "Échantillon"];

    /// <summary>Motifs proposés pour un retour fournisseur.</summary>
    public static IReadOnlyList<string> MotifsRetour { get; } = ["Pièce défectueuse", "Garantie", "Erreur de livraison", "Ancienne pièce (consigne)"];
}
