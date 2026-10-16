namespace TruckParts.Domain.Entities;

/// <summary>Bâtiment ou site qui a son propre stock (MAG, DEP2…).</summary>
public class Depot
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Nom { get; set; } = "";
    public string? Adresse { get; set; }
    public bool Actif { get; set; } = true;
}

public enum TypeZone
{
    Rayonnage,
    Comptoir,
    Sol,
    Exterieur,
    Huiles,
    Reserve,
    Reception,
    Quarantaine,
    Consignes,
}

/// <summary>Partie d'un dépôt qui a un usage (docs/09 §1). REC, QUA et CON ne sont pas vendables.</summary>
public class Zone
{
    public int Id { get; set; }
    public int DepotId { get; set; }
    public Depot Depot { get; set; } = null!;
    public string Code { get; set; } = "";
    public string Nom { get; set; } = "";
    public TypeZone Type { get; set; }
    public bool Vendable { get; set; } = true;
}

/// <summary>Adresse physique d'un rangement : A-03-2-05 = allée A, travée 03, niveau 2, casier 05.</summary>
public class Emplacement
{
    public int Id { get; set; }
    public int DepotId { get; set; }
    public Depot Depot { get; set; } = null!;
    public int ZoneId { get; set; }
    public Zone Zone { get; set; } = null!;

    /// <summary>Code complet, unique dans le dépôt, en majuscules.</summary>
    public string Code { get; set; } = "";
    public string? Allee { get; set; }
    public string? Travee { get; set; }
    public string? Niveau { get; set; }
    public string? Casier { get; set; }

    /// <summary>Ordre de passage pour préparer une commande en marchant le moins possible.</summary>
    public int OrdreParcours { get; set; }
    public decimal? PoidsMax { get; set; }
    public bool Actif { get; set; } = true;
    public string? Notes { get; set; }
}

/// <summary>Où un article est rangé. Un seul emplacement principal par article (là où on le prend).</summary>
public class ArticleEmplacement : IVersionne
{
    public int ArticleId { get; set; }
    public int Version { get; set; }
    public int EmplacementId { get; set; }
    public Emplacement Emplacement { get; set; } = null!;
    public bool Principal { get; set; }

    /// <summary>Mode détaillé (docs/09 §3) : quantité rangée à cet endroit. Inutilisée en mode simple (tout est « au principal »).</summary>
    public decimal Quantite { get; set; }
}

public enum TypeMouvement
{
    StockInitial,
    Achat,
    Vente,
    RetourClient,
    RetourFournisseur,
    Ajustement,
    Inventaire,
    Casse,
    Transfert,

    /// <summary>Bon de sortie : perte, usage interne, échantillon (la casse a son propre type).</summary>
    Sortie,
}

/// <summary>Toute entrée ou sortie de stock (le stock ne change jamais sans mouvement).</summary>
public class MouvementStock
{
    public long Id { get; set; }
    public int ArticleId { get; set; }
    public Article Article { get; set; } = null!;
    public DateTime DateUtc { get; set; }
    public TypeMouvement Type { get; set; }

    /// <summary>Positif pour une entrée, négatif pour une sortie.</summary>
    public decimal Quantite { get; set; }

    /// <summary>Stock de l'article juste après ce mouvement.</summary>
    public decimal StockApres { get; set; }
    public decimal CoutUnitaire { get; set; }

    /// <summary>Numéro du document à l'origine du mouvement (facture, bon de réception…), s'il y en a un.</summary>
    public string? Document { get; set; }
    public string? Motif { get; set; }

    public int? EmplacementSourceId { get; set; }
    public int? EmplacementDestinationId { get; set; }

    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
}
