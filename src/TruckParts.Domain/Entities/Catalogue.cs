namespace TruckParts.Domain.Entities;

/// <summary>Famille de pièces (Freinage, Filtration…). Une sous-famille est une famille avec un parent.</summary>
public class Famille
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";

    /// <summary>Famille mère, si c'est une sous-famille (deux niveaux au maximum).</summary>
    public int? ParentId { get; set; }
    public Famille? Parent { get; set; }
    public List<Famille> SousFamilles { get; set; } = [];
}

/// <summary>Fabricant de la pièce : ZF, Knorr-Bremse, WABCO, Bosch, Sachs, Febi…</summary>
public class MarqueFabricant
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
}

/// <summary>Marque de camion : Renault Trucks, Volvo, MAN, Mercedes-Benz, DAF, Scania, Iveco.</summary>
public class MarqueVehicule
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public List<ModeleVehicule> Modeles { get; set; } = [];
}

/// <summary>Modèle de camion (Premium, Magnum, FH, TGX…), avec son moteur.</summary>
public class ModeleVehicule
{
    public int Id { get; set; }
    public int MarqueVehiculeId { get; set; }
    public MarqueVehicule MarqueVehicule { get; set; } = null!;
    public string Nom { get; set; } = "";
    public string? Moteur { get; set; }
    public string? Puissance { get; set; }
}

public enum EtatArticle
{
    Neuf,
    EchangeStandard,
    Occasion,
}

public enum TypeReference
{
    OE,
    Aftermarket,
    Fournisseur,
    Ancienne,
}

/// <summary>Une pièce vendue par le magasin (docs/04 — Catalogue).</summary>
public class Article : IVersionne
{
    public int Id { get; set; }
    public int Version { get; set; }

    /// <summary>Code interne du magasin, en majuscules, unique.</summary>
    public string Code { get; set; } = "";

    /// <summary>Code sans espace ni séparateur, pour la recherche.</summary>
    public string CodeNormalise { get; set; } = "";

    public string Designation { get; set; } = "";

    /// <summary>Désignation en majuscules sans accents, pour la recherche.</summary>
    public string DesignationRecherche { get; set; } = "";

    public int? FamilleId { get; set; }
    public Famille? Famille { get; set; }
    public int? MarqueFabricantId { get; set; }
    public MarqueFabricant? MarqueFabricant { get; set; }

    public EtatArticle Etat { get; set; } = EtatArticle.Neuf;
    public string Unite { get; set; } = "U";
    public string? CodeBarres { get; set; }
    public int GarantieMois { get; set; }
    public decimal? PoidsKg { get; set; }
    public string? Photo { get; set; }
    public string? Notes { get; set; }

    // Prix en DA (stockés en centimes).
    public decimal PrixAchatDernier { get; set; }
    public decimal Pmp { get; set; }
    public decimal PrixDetail { get; set; }
    public decimal PrixGarage { get; set; }
    public decimal PrixRevendeur { get; set; }

    /// <summary>Consigne encaissée pour une pièce en échange standard (0 si aucune).</summary>
    public decimal MontantConsigne { get; set; }

    public bool EstKit { get; set; }

    /// <summary>Stock total. Ne change que par un <see cref="MouvementStock"/>.</summary>
    public decimal StockQte { get; set; }
    public decimal StockMin { get; set; }
    public decimal StockMax { get; set; }

    public bool Actif { get; set; } = true;
    public DateTime CreeLeUtc { get; set; }
    public DateTime ModifieLeUtc { get; set; }

    public List<ArticleReference> References { get; set; } = [];
    public List<ArticleCompatibilite> Compatibilites { get; set; } = [];
    public List<KitComposant> Composants { get; set; } = [];
    public List<ArticleEmplacement> Emplacements { get; set; } = [];
}

/// <summary>Numéro de la pièce chez un constructeur, une marque ou un fournisseur.</summary>
public class ArticleReference
{
    public int Id { get; set; }
    public int ArticleId { get; set; }
    public TypeReference Type { get; set; } = TypeReference.OE;

    /// <summary>Marque du numéro : Renault Trucks, MAN, Volvo, Febi…</summary>
    public string Marque { get; set; } = "";
    public string Numero { get; set; } = "";

    /// <summary>Numéro sans espace ni séparateur, en majuscules (51.05501-7174 → 51055017174).</summary>
    public string NumeroNormalise { get; set; } = "";
}

/// <summary>Camion sur lequel la pièce se monte.</summary>
public class ArticleCompatibilite
{
    public int Id { get; set; }
    public int ArticleId { get; set; }
    public int ModeleVehiculeId { get; set; }
    public ModeleVehicule ModeleVehicule { get; set; } = null!;
    public int? AnneeDebut { get; set; }
    public int? AnneeFin { get; set; }
    public string? Note { get; set; }
}

/// <summary>Composant d'un article vendu en kit (ex. kit embrayage = disque + mécanisme + butée).</summary>
public class KitComposant
{
    public int KitId { get; set; }
    public int ComposantId { get; set; }
    public Article Composant { get; set; } = null!;
    public decimal Quantite { get; set; } = 1;
}
