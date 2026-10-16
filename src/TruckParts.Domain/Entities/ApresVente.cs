namespace TruckParts.Domain.Entities;

/// <summary>Certificat de garantie (docs/08 §3.12) d'une pièce vendue : numéro de série, durée, conditions.</summary>
public class CertificatGarantie
{
    public int Id { get; set; }

    /// <summary>GR-2026-00001.</summary>
    public string Numero { get; set; } = "";
    public int DocumentId { get; set; }
    public string DocumentNumero { get; set; } = "";
    public int LigneDocumentId { get; set; }
    public int? ArticleId { get; set; }
    public string Code { get; set; } = "";
    public string Designation { get; set; } = "";
    public string? Reference { get; set; }
    public int ClientId { get; set; }
    public string ClientNom { get; set; } = "";
    public string? NumeroSerie { get; set; }
    public DateTime DateDebutUtc { get; set; }
    public int Mois { get; set; }
    public DateTime DateFinUtc { get; set; }
    public string Conditions { get; set; } = "";
    public string NomUtilisateur { get; set; } = "";
    public DateTime CreeLeUtc { get; set; }
    public int NombreImpressions { get; set; }
    public int? ModeleVersionId { get; set; }
}

/// <summary>Une lettre de relance envoyée à un client (docs/08 §3.15) : niveau 1 amical, 2 ferme, 3 mise en demeure.</summary>
public class RelanceClient
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public int Niveau { get; set; }
    public DateTime DateUtc { get; set; }

    /// <summary>Somme échue au moment de la relance.</summary>
    public decimal MontantEchu { get; set; }

    /// <summary>Numéros des documents relancés.</summary>
    public string Documents { get; set; } = "";
    public string NomUtilisateur { get; set; } = "";
    public int? ModeleVersionId { get; set; }
}
