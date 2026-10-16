namespace TruckParts.Domain.Entities;

/// <summary>
/// Catalogue (liste de prix) d'un fournisseur, importé depuis son fichier Excel. Un seul par fournisseur : un nouvel
/// import remplace le précédent. Sert à mettre à jour les prix d'achat, à retrouver une pièce qu'on n'a pas encore,
/// et à comparer les fournisseurs.
/// </summary>
public class TarifFournisseur
{
    public int Id { get; set; }
    public int FournisseurId { get; set; }
    public Fournisseur Fournisseur { get; set; } = null!;
    public string NomFichier { get; set; } = "";
    public DateTime DateUtc { get; set; }

    /// <summary>Devise des prix du fichier (celle du fournisseur) et taux en DA utilisé pour comparer.</summary>
    public string Devise { get; set; } = "DA";
    public decimal TauxChange { get; set; } = 1;
    public int NombreLignes { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public List<LigneTarifFournisseur> Lignes { get; set; } = [];
}

public class LigneTarifFournisseur
{
    public long Id { get; set; }
    public int TarifId { get; set; }

    /// <summary>La référence du fournisseur, telle qu'il l'écrit, et sans séparateurs (pour la recherche).</summary>
    public string Reference { get; set; } = "";
    public string ReferenceNormalisee { get; set; } = "";
    public string Designation { get; set; } = "";
    public string DesignationRecherche { get; set; } = "";
    public string? Marque { get; set; }

    /// <summary>Références d'origine (OE) du fichier, et leurs formes sans séparateurs entre « | » (« |7420541379|5001866352| »).</summary>
    public string? ReferencesOE { get; set; }
    public string ReferencesOENormalisees { get; set; } = "";

    /// <summary>Prix net dans la devise du fournisseur (remise du fichier déjà déduite) et en DA au taux du catalogue.</summary>
    public decimal Prix { get; set; }
    public decimal PrixDA { get; set; }
    public decimal? Conditionnement { get; set; }
    public string? Disponibilite { get; set; }

    /// <summary>Notre article correspondant, trouvé à l'import (lien fournisseur, référence ou numéro OE).</summary>
    public int? ArticleId { get; set; }
}
