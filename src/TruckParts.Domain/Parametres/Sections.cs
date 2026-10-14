namespace TruckParts.Domain.Parametres;

/// <summary>Clés des sections de paramètres stockées dans la table Parametres.</summary>
public static class ClesParametres
{
    public const string Societe = "societe";
    public const string Fiscalite = "fiscalite";
    public const string Sauvegarde = "sauvegarde";

    /// <summary>Préférence d'affichage propre à chaque poste (clair / sombre).</summary>
    public static string Theme(string poste) => $"ui.theme.{poste}";
}

/// <summary>Identité du magasin, imprimée sur les factures (décret exécutif 05-468).</summary>
public sealed class SocieteInfo
{
    public string RaisonSociale { get; set; } = "";
    public string FormeJuridique { get; set; } = "";
    public string Activite { get; set; } = "Pièces de rechange poids lourds";
    public string Adresse { get; set; } = "";
    public string Ville { get; set; } = "";
    public string Telephone { get; set; } = "";
    public string Telephone2 { get; set; } = "";
    public string Email { get; set; } = "";
    public string CapitalSocial { get; set; } = "";
    public string Rc { get; set; } = "";
    public string Nif { get; set; } = "";
    public string Nis { get; set; } = "";
    public string ArticleImposition { get; set; } = "";
    public string Rib { get; set; } = "";

    /// <summary>Nom du fichier logo dans le dossier Images des données.</summary>
    public string? LogoFichier { get; set; }
}

public enum RegimeFiscal
{
    /// <summary>Le magasin ne facture pas la TVA (cas confirmé du magasin).</summary>
    SansTva = 0,

    /// <summary>Pour un éventuel changement de régime : colonnes HT / TVA / TTC.</summary>
    AvecTva = 1,
}

public sealed class FiscaliteInfo
{
    public string Pays { get; set; } = "DZ";
    public string Devise { get; set; } = "DA";
    public RegimeFiscal Regime { get; set; } = RegimeFiscal.SansTva;

    /// <summary>Utilisé seulement en régime « Avec TVA ».</summary>
    public decimal TauxTvaNormal { get; set; } = 19m;

    public bool DroitTimbreActif { get; set; }

    /// <summary>Texte imprimé sous les totaux si le comptable le demande.</summary>
    public string MentionFiscale { get; set; } = "";
}

public sealed class SauvegardeConfig
{
    /// <summary>Dossier des sauvegardes ; vide = dossier par défaut dans les données de l'application.</summary>
    public string? Dossier { get; set; }

    public int NombreAConserver { get; set; } = 30;

    public bool Automatique { get; set; } = true;
}
