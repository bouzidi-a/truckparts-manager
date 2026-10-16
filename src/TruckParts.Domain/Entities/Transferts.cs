namespace TruckParts.Domain.Entities;

/// <summary>
/// Bon de transfert entre dépôts (BT, docs/08 §3.20) : du stock part d'un dépôt vers un autre. Le stock total ne change
/// pas ; les quantités passent d'un emplacement du dépôt de départ à un emplacement du dépôt d'arrivée (mode détaillé).
/// </summary>
public class BonTransfert
{
    public const string Prefixe = "BT";

    public int Id { get; set; }
    public string Numero { get; set; } = "";
    public DateTime DateUtc { get; set; }
    public int DepotSourceId { get; set; }
    public string DepotSourceNom { get; set; } = "";
    public int DepotDestinationId { get; set; }
    public string DepotDestinationNom { get; set; } = "";

    /// <summary>Chauffeur, camion… (facultatif, imprimé sur le bon).</summary>
    public string? Transporteur { get; set; }
    public string? Note { get; set; }
    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public int NombreImpressions { get; set; }
    public int? ModeleVersionId { get; set; }
    public List<LigneTransfert> Lignes { get; set; } = [];
}

public class LigneTransfert
{
    public int Id { get; set; }
    public int BonId { get; set; }
    public int Ordre { get; set; }
    public int ArticleId { get; set; }
    public string Code { get; set; } = "";
    public string Designation { get; set; } = "";
    public decimal Quantite { get; set; }

    /// <summary>Codes des emplacements, gardés tels qu'au moment du transfert.</summary>
    public string EmplacementSource { get; set; } = "";
    public string EmplacementDestination { get; set; } = "";

    /// <summary>PMP au moment du transfert (valeur de la marchandise déplacée).</summary>
    public decimal CoutUnitaire { get; set; }
}
