namespace TruckParts.Domain.Entities;

public enum StatutInventaire
{
    EnCours,
    Valide,
    Annule,
}

/// <summary>Ce que couvre un inventaire : tout le magasin, une zone, une allée (comptage tournant) ou une famille.</summary>
public enum PerimetreInventaire
{
    Tout,
    Zone,
    Allee,
    Famille,
}

/// <summary>
/// Un inventaire (docs/08 §3.23, docs/09 §7) : la liste des articles à compter dans l'ordre de passage, ce qui a été
/// compté, et à la validation les ajustements de stock (mouvements « Inventaire »).
/// </summary>
public class Inventaire
{
    public int Id { get; set; }

    /// <summary>INV-2026-00001, donné à la création (la fiche de comptage s'imprime avec).</summary>
    public string Numero { get; set; } = "";
    public string Libelle { get; set; } = "";
    public PerimetreInventaire Perimetre { get; set; }

    /// <summary>Code de la zone ou de l'allée, ou identifiant de la famille.</summary>
    public string? PerimetreValeur { get; set; }
    public StatutInventaire Statut { get; set; } = StatutInventaire.EnCours;
    public DateTime CreeLeUtc { get; set; }
    public DateTime? ValideLeUtc { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public string? NomValidePar { get; set; }
    public string? Note { get; set; }
    public List<LigneInventaire> Lignes { get; set; } = [];
}

public class LigneInventaire
{
    public int Id { get; set; }
    public int InventaireId { get; set; }
    public int ArticleId { get; set; }
    public string Code { get; set; } = "";
    public string Designation { get; set; } = "";

    /// <summary>Emplacement principal (où compter) et son ordre de passage.</summary>
    public string? Emplacement { get; set; }
    public int OrdreParcours { get; set; }

    /// <summary>Stock de l'application au moment du comptage (ou de la création tant que la ligne n'est pas comptée).</summary>
    public decimal QuantiteTheorique { get; set; }
    public decimal? QuantiteComptee { get; set; }
    public DateTime? CompteeLeUtc { get; set; }
    public string? CompteePar { get; set; }

    /// <summary>PMP au moment du comptage, pour la valeur de l'écart.</summary>
    public decimal CoutUnitaire { get; set; }

    /// <summary>Article trouvé en rayon mais pas prévu dans cet inventaire.</summary>
    public bool Ajoutee { get; set; }
}
