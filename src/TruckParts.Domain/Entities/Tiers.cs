namespace TruckParts.Domain.Entities;

public enum TypeClient
{
    Particulier,
    Garage,
    Transporteur,
    Revendeur,
}

/// <summary>Colonne de prix de l'article utilisée pour un client.</summary>
public enum NiveauPrix
{
    Detail,
    Garage,
    Revendeur,
}

/// <summary>Client du magasin (docs/03 M2). Jamais supprimé : désactivé.</summary>
public class Client
{
    public int Id { get; set; }

    /// <summary>Code unique, attribué automatiquement (1, 2, 3…).</summary>
    public string Code { get; set; } = "";
    public TypeClient Type { get; set; } = TypeClient.Particulier;

    /// <summary>Nom ou raison sociale.</summary>
    public string Nom { get; set; } = "";

    /// <summary>Nom en majuscules sans accents, pour la recherche.</summary>
    public string NomRecherche { get; set; } = "";
    public string? FormeJuridique { get; set; }
    public string? Activite { get; set; }
    public string? Contact { get; set; }
    public string? Telephone { get; set; }
    public string? Telephone2 { get; set; }

    /// <summary>Chiffres des deux téléphones (« 0550 12 34 56 » → « 0550123456 »), pour la recherche.</summary>
    public string TelephonesRecherche { get; set; } = "";
    public string? Email { get; set; }
    public string? Adresse { get; set; }
    public string? Ville { get; set; }

    // Identifiants imprimés sur les factures d'un client professionnel.
    public string? Rc { get; set; }
    public string? Nif { get; set; }
    public string? Nis { get; set; }
    public string? Ai { get; set; }

    // Conditions de vente.
    public NiveauPrix NiveauPrix { get; set; } = NiveauPrix.Detail;
    public decimal RemisePct { get; set; }
    public decimal PlafondCredit { get; set; }
    public int DelaiPaiementJours { get; set; }

    /// <summary>Client bloqué : vente au comptant seulement.</summary>
    public bool Bloque { get; set; }

    /// <summary>Ce que le client devait au démarrage de l'application (positif = il nous doit).</summary>
    public decimal SoldeInitial { get; set; }

    /// <summary>Le client « Comptoir » des ventes anonymes au comptant : toujours présent, jamais désactivé.</summary>
    public bool EstComptoir { get; set; }

    public string? Notes { get; set; }
    public bool Actif { get; set; } = true;
    public DateTime CreeLeUtc { get; set; }
    public DateTime ModifieLeUtc { get; set; }

    public List<VehiculeClient> Vehicules { get; set; } = [];
    public List<ClientFavori> Favoris { get; set; } = [];
}

/// <summary>Camion du parc d'un client.</summary>
public class VehiculeClient
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public int? ModeleVehiculeId { get; set; }
    public ModeleVehicule? ModeleVehicule { get; set; }
    public string? Immatriculation { get; set; }

    /// <summary>Immatriculation sans espaces ni tirets, pour la recherche.</summary>
    public string ImmatriculationRecherche { get; set; } = "";
    public string? Vin { get; set; }
    public string? NumeroParc { get; set; }
    public int? Annee { get; set; }
    public string? Moteur { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Pièce que le client achète souvent.</summary>
public class ClientFavori
{
    public int ClientId { get; set; }
    public int ArticleId { get; set; }
    public Article Article { get; set; } = null!;
}

/// <summary>Fournisseur (docs/03 M3). Jamais supprimé : désactivé.</summary>
public class Fournisseur
{
    public int Id { get; set; }

    /// <summary>Code unique, attribué automatiquement (1, 2, 3…).</summary>
    public string Code { get; set; } = "";
    public string Nom { get; set; } = "";
    public string NomRecherche { get; set; } = "";
    public string? Contact { get; set; }
    public string? Telephone { get; set; }
    public string? Telephone2 { get; set; }
    public string TelephonesRecherche { get; set; } = "";
    public string? Email { get; set; }
    public string? Adresse { get; set; }
    public string? Ville { get; set; }
    public string Pays { get; set; } = "Algérie";

    /// <summary>Fournisseur à l'étranger (achats en devise, frais d'approche à l'étape 5).</summary>
    public bool EstImport { get; set; }
    public string Devise { get; set; } = "DA";
    public int DelaiLivraisonJours { get; set; }
    public string? ConditionsPaiement { get; set; }

    public string? Rc { get; set; }
    public string? Nif { get; set; }
    public string? Nis { get; set; }
    public string? Ai { get; set; }
    public string? Rib { get; set; }

    /// <summary>Ce que le magasin devait au fournisseur au démarrage de l'application (positif = on lui doit).</summary>
    public decimal SoldeInitial { get; set; }

    public string? Notes { get; set; }
    public bool Actif { get; set; } = true;
    public DateTime CreeLeUtc { get; set; }
    public DateTime ModifieLeUtc { get; set; }
}

/// <summary>Un article acheté chez un fournisseur : sa référence chez lui et son dernier prix.</summary>
public class ArticleFournisseur
{
    public int ArticleId { get; set; }
    public Article Article { get; set; } = null!;
    public int FournisseurId { get; set; }
    public Fournisseur Fournisseur { get; set; } = null!;
    public string? ReferenceFournisseur { get; set; }

    /// <summary>Référence sans séparateurs, pour retrouver l'article par le numéro du fournisseur.</summary>
    public string ReferenceNormalisee { get; set; } = "";
    public decimal DernierPrix { get; set; }
    public int? DelaiJours { get; set; }

    /// <summary>Fournisseur habituel de l'article (un seul par article).</summary>
    public bool Prefere { get; set; }
}
