using TruckParts.Domain.Impression;

namespace TruckParts.Domain.Entities;

/// <summary>Un modèle de document A4 dessiné par le gérant (docs/11 §6, §11) : « Facture — Classique », « Facture — Garage »…</summary>
public class ModeleDocument
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public TypeModele Type { get; set; }

    /// <summary>Modèle utilisé quand le vendeur n'en choisit pas un autre ; un seul par type.</summary>
    public bool ParDefaut { get; set; }

    /// <summary>Faux = supprimé de la liste (gardé pour réimprimer les anciens documents).</summary>
    public bool Actif { get; set; } = true;

    /// <summary>Numéro de la dernière version enregistrée.</summary>
    public int VersionCourante { get; set; }

    /// <summary>Modèle de départ (Classique, Moderne, Compact) pour « revenir au dessin d'origine ».</summary>
    public string Depart { get; set; } = "Classique";
    public DateTime CreeLeUtc { get; set; }
}

/// <summary>
/// Une version enregistrée d'un modèle : chaque enregistrement en crée une nouvelle et un document imprimé garde la sienne,
/// pour que les anciennes factures se réimpriment toujours à l'identique (docs/11 §9).
/// </summary>
public class ModeleVersion
{
    public int Id { get; set; }
    public int ModeleId { get; set; }
    public ModeleDocument Modele { get; set; } = null!;
    public int Numero { get; set; }

    /// <summary><see cref="ModeleContenu"/> en JSON.</summary>
    public string Contenu { get; set; } = "";
    public string NomUtilisateur { get; set; } = "";
    public DateTime CreeLeUtc { get; set; }
}
