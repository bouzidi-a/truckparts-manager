namespace TruckParts.Domain.Entities;

/// <summary>Documents de vente de la v1 (docs/08). Le préfixe de numérotation est dans <see cref="TypesDocument"/>.</summary>
public enum TypeDocument
{
    Ticket,
    Devis,
    Proforma,
    BonLivraison,
    Facture,
    Avoir,
    RetourConsigne,

    /// <summary>Bon de commande client (BCC) : commande ferme, sans effet sur le stock ni le solde ; se convertit en BL ou facture.</summary>
    CommandeClient,

    /// <summary>Facture d'acompte (FAC) : avance payée sur une commande ; la facture finale la déduit.</summary>
    FactureAcompte,
}

public enum StatutDocument
{
    /// <summary>En cours de saisie, sans numéro.</summary>
    Brouillon,

    /// <summary>Vente mise en attente au comptoir (le mécanicien est allé vérifier le camion).</summary>
    EnAttente,

    /// <summary>Numéroté et verrouillé : ne se modifie plus (correction par avoir).</summary>
    Valide,

    /// <summary>Devis ou proforma abandonné, ou brouillon supprimé.</summary>
    Annule,
}

/// <summary>Un document de vente : en-tête, client, totaux et lignes (docs/04 — Documents).</summary>
public class Document : IVersionne
{
    public int Id { get; set; }
    public int Version { get; set; }
    public TypeDocument Type { get; set; }
    public StatutDocument Statut { get; set; } = StatutDocument.Brouillon;

    /// <summary>Numéro sans trou (FA-2026-00001), donné à la validation.</summary>
    public string? Numero { get; set; }
    public DateTime CreeLeUtc { get; set; }
    public DateTime? DateUtc { get; set; }

    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public int? VehiculeClientId { get; set; }

    // Copie du client au moment de la validation : une facture ne change plus si la fiche client change.
    public string ClientNom { get; set; } = "";
    public string? ClientAdresse { get; set; }
    public string? ClientIdentifiants { get; set; }

    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";

    /// <summary>Document dont celui-ci est issu (devis → BL, facture → avoir, ticket → facture sur ticket).</summary>
    public int? OrigineId { get; set; }

    /// <summary>Pour un ticket ou un BL : la facture qui l'a repris (une seule fois).</summary>
    public int? FactureId { get; set; }

    /// <summary>BL avec les prix (chiffré) ou seulement les quantités.</summary>
    public bool Chiffre { get; set; } = true;
    public DateTime? DateValiditeUtc { get; set; }
    public DateTime? DateEcheanceUtc { get; set; }

    /// <summary>Vrai si la validation a sorti (ou rentré) du stock.</summary>
    public bool MouvementeStock { get; set; }

    /// <summary>+1 : le client nous doit le net ; −1 : on lui doit (avoir, retour consigne) ; 0 : sans effet (devis, facture de BL).</summary>
    public int SensSolde { get; set; }

    public decimal TotalBrut { get; set; }
    public decimal TotalRemise { get; set; }
    public decimal TotalConsigne { get; set; }
    public decimal NetAPayer { get; set; }

    /// <summary>Acomptes déjà facturés (FAC) déduits de ce document : le net à payer est après déduction.</summary>
    public decimal TotalAcomptes { get; set; }
    public string? Note { get; set; }
    public int NombreImpressions { get; set; }

    /// <summary>Version du modèle A4 utilisée à la première impression : les réimpressions la reprennent (docs/11 §9).</summary>
    public int? ModeleVersionId { get; set; }

    public List<LigneDocument> Lignes { get; set; } = [];
}

public class LigneDocument
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public int Ordre { get; set; }
    public int? ArticleId { get; set; }
    public string Code { get; set; } = "";
    public string Designation { get; set; } = "";

    /// <summary>Référence OE imprimée (copiée de l'article).</summary>
    public string? Reference { get; set; }
    public string? Emplacement { get; set; }
    public decimal Quantite { get; set; }
    public decimal PrixUnitaire { get; set; }
    public decimal RemisePct { get; set; }

    /// <summary>Consigne par unité, encaissée en plus quand l'ancienne pièce n'est pas rendue.</summary>
    public decimal ConsigneUnitaire { get; set; }

    /// <summary>Coût (PMP) au moment de la vente, pour la marge.</summary>
    public decimal CoutUnitaire { get; set; }

    /// <summary>Quantité × prix − remise (sans la consigne).</summary>
    public decimal Total { get; set; }

    /// <summary>Avoir : la pièce revient en rayon (vrai) ou part en quarantaine, défectueuse (faux).</summary>
    public bool RetourEnStock { get; set; } = true;

    /// <summary>Avoir : ligne du document d'origine qui est retournée.</summary>
    public int? LigneOrigineId { get; set; }
}

public enum ModePaiement
{
    Especes,
    Cheque,
    Virement,
    Carte,
}

/// <summary>Argent reçu d'un client (encaissement) ou rendu à un client (remboursement).</summary>
public class Reglement
{
    public int Id { get; set; }
    public string Numero { get; set; } = "";
    public DateTime DateUtc { get; set; }
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;

    /// <summary>+1 encaissement, −1 remboursement.</summary>
    public int Sens { get; set; } = 1;
    public ModePaiement Mode { get; set; }
    public decimal Montant { get; set; }
    public string? NumeroCheque { get; set; }
    public string? Banque { get; set; }
    public DateTime? DateEcheanceUtc { get; set; }
    public int? SessionCaisseId { get; set; }
    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public string? Note { get; set; }
    public List<AffectationReglement> Affectations { get; set; } = [];
}

/// <summary>Part d'un règlement affectée à un document (paiements partiels et multi-documents).</summary>
public class AffectationReglement
{
    public int Id { get; set; }
    public int ReglementId { get; set; }
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public decimal Montant { get; set; }
}

public enum StatutConsigne
{
    Ouverte,
    Retournee,
    Perdue,
}

/// <summary>Consigne d'une pièce en échange standard : encaissée à la vente, rendue au retour de l'ancienne pièce.</summary>
public class Consigne
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public int ArticleId { get; set; }
    public Article Article { get; set; } = null!;
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public decimal Quantite { get; set; }
    public decimal Montant { get; set; }
    public StatutConsigne Statut { get; set; } = StatutConsigne.Ouverte;
    public DateTime? DateRetourUtc { get; set; }
    public decimal MontantRembourse { get; set; }
    public int? RetourDocumentId { get; set; }
}

/// <summary>Une journée de caisse d'un utilisateur : fond de caisse, puis comptage à la clôture.</summary>
public class SessionCaisse
{
    public int Id { get; set; }
    public int UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public DateTime OuvertureUtc { get; set; }
    public decimal FondInitial { get; set; }
    public DateTime? ClotureUtc { get; set; }
    public decimal? Attendu { get; set; }
    public decimal? Compte { get; set; }
    public decimal? Ecart { get; set; }
    public string? Note { get; set; }
    public string? NumeroZ { get; set; }
}

/// <summary>Dépense du magasin (loyer, électricité, transport…).</summary>
public class Depense
{
    public int Id { get; set; }
    public DateTime DateUtc { get; set; }
    public string Categorie { get; set; } = "";
    public decimal Montant { get; set; }
    public ModePaiement Mode { get; set; } = ModePaiement.Especes;
    public string? Note { get; set; }
    public int? SessionCaisseId { get; set; }
    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
}

/// <summary>Préfixes et règles fixes de chaque type de document.</summary>
public static class TypesDocument
{
    public static string Prefixe(TypeDocument type) => type switch
    {
        TypeDocument.Ticket => "TK",
        TypeDocument.Devis => "DV",
        TypeDocument.Proforma => "PF",
        TypeDocument.BonLivraison => "BL",
        TypeDocument.Facture => "FA",
        TypeDocument.Avoir => "AV",
        TypeDocument.RetourConsigne => "RCS",
        TypeDocument.CommandeClient => "BCC",
        TypeDocument.FactureAcompte => "FAC",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    /// <summary>Document qui sort du stock et compte dans le solde du client (s'il n'est pas repris d'un autre).</summary>
    public static bool EstVente(TypeDocument type) => type is TypeDocument.Ticket or TypeDocument.BonLivraison or TypeDocument.Facture;

    /// <summary>Offre de prix, sans effet sur le stock ni le solde.</summary>
    public static bool EstOffre(TypeDocument type) => type is TypeDocument.Devis or TypeDocument.Proforma or TypeDocument.CommandeClient;

    public const string PrefixeReglement = "RG";
    public const string PrefixeZ = "Z";
}
