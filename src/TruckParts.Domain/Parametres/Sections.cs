namespace TruckParts.Domain.Parametres;

/// <summary>Clés des sections de paramètres stockées dans la table Parametres.</summary>
public static class ClesParametres
{
    public const string Societe = "societe";
    public const string Fiscalite = "fiscalite";
    public const string Sauvegarde = "sauvegarde";
    public const string TarifsClients = "tarifs_clients";
    public const string ModelesImpression = "modeles_impression";
    public const string CalibrationImpression = "calibration_impression";
    public const string Stock = "stock";
    public const string ApresVente = "apres_vente";

    /// <summary>Préférence d'affichage propre à chaque poste (clair / sombre).</summary>
    public static string Theme(string poste) => $"ui.theme.{poste}";

    /// <summary>Menu de gauche réduit aux icônes sur ce poste (« oui » / « non »).</summary>
    public static string MenuReduit(string poste) => $"ui.menu-reduit.{poste}";

    /// <summary>Imprimantes A4 et ticket propres à chaque poste (chaque PC a les siennes).</summary>
    public static string Imprimantes(string poste) => $"poste.imprimantes.{poste}";

    /// <summary>Langue de la dernière session sur ce poste (pour la fenêtre de connexion).</summary>
    public static string Langue(string poste) => $"ui.langue.{poste}";
}

/// <summary>Imprimantes choisies sur un poste (remplacent celles de la section commune « modèles d'impression »).</summary>
public sealed class ImprimantesPoste
{
    public string? ImprimanteA4 { get; set; }
    public string? ImprimanteTicket { get; set; }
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

    /// <summary>Nom, activité et adresse en arabe, pour les factures bilingues (variables « _ar »).</summary>
    public string RaisonSocialeArabe { get; set; } = "";
    public string ActiviteArabe { get; set; } = "";
    public string AdresseArabe { get; set; } = "";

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

/// <summary>Conditions par défaut d'un type de client : niveau de prix et remise (docs/03 M2).</summary>
public sealed class TarifTypeClient
{
    public Entities.TypeClient Type { get; set; }
    public Entities.NiveauPrix NiveauPrix { get; set; }
    public decimal RemisePct { get; set; }
}

/// <summary>Tarifs par type de client, appliqués à la création d'un client de ce type.</summary>
public sealed class TarifsClients
{
    public List<TarifTypeClient> Types { get; set; } =
    [
        new() { Type = Entities.TypeClient.Particulier, NiveauPrix = Entities.NiveauPrix.Detail },
        new() { Type = Entities.TypeClient.Garage, NiveauPrix = Entities.NiveauPrix.Garage },
        new() { Type = Entities.TypeClient.Transporteur, NiveauPrix = Entities.NiveauPrix.Garage },
        new() { Type = Entities.TypeClient.Revendeur, NiveauPrix = Entities.NiveauPrix.Revendeur },
    ];

    public TarifTypeClient Pour(Entities.TypeClient type) =>
        Types.FirstOrDefault(t => t.Type == type) ?? new TarifTypeClient { Type = type, NiveauPrix = Entities.NiveauPrix.Detail };
}

/// <summary>
/// Réglages d'impression : imprimantes, ce qui se passe après une vente, le ticket 80 mm, et les réglages du premier
/// éditeur (étape 4 : couleur, police, titres, colonnes, textes) qui servent de point de départ aux nouveaux modèles A4.
/// Les documents A4 eux-mêmes sont dessinés dans les modèles (<see cref="Entities.ModeleDocument"/>).
/// </summary>
public sealed class ModelesImpression
{
    /// <summary>Modèle de départ : « Classique », « Moderne » ou « Compact ».</summary>
    public string Modele { get; set; } = "Classique";
    public string CouleurPrincipale { get; set; } = "#185FA5";
    public string Police { get; set; } = "Segoe UI";
    public double TaillePolice { get; set; } = 10;
    public bool AfficherLogo { get; set; } = true;

    /// <summary>« Gauche », « Droite » ou « Centre ».</summary>
    public string PositionLogo { get; set; } = "Gauche";

    public string TitreFacture { get; set; } = "FACTURE";
    public string TitreBonLivraison { get; set; } = "BON DE LIVRAISON";
    public string TitreDevis { get; set; } = "DEVIS";
    public string TitreProforma { get; set; } = "FACTURE PROFORMA";
    public string TitreAvoir { get; set; } = "FACTURE D'AVOIR";
    public string TitreTicket { get; set; } = "TICKET";
    public string TitreRetourConsigne { get; set; } = "RETOUR DE CONSIGNE";

    public bool ColonneCode { get; set; } = true;
    public bool ColonneReference { get; set; } = true;
    public bool ColonneRemise { get; set; } = true;

    /// <summary>Emplacement de chaque ligne sur le bon de livraison (aide à la préparation).</summary>
    public bool ColonneEmplacementBL { get; set; } = true;

    public string LibelleCode { get; set; } = "Code";
    public string LibelleDesignation { get; set; } = "Désignation";
    public string LibelleReference { get; set; } = "Réf. OE";
    public string LibelleQuantite { get; set; } = "Qté";
    public string LibellePrix { get; set; } = "P.U. (DA)";
    public string LibelleRemise { get; set; } = "Rem. %";
    public string LibelleMontant { get; set; } = "Montant (DA)";

    /// <summary>Petite phrase sous le nom du magasin (spécialités, marques).</summary>
    public string TexteEntete { get; set; } = "Pièces de rechange poids lourds — Renault Trucks, Volvo, MAN, Mercedes, DAF, Scania, Iveco";

    /// <summary>Mention à faire confirmer par le comptable (ex. « Non assujetti à la TVA »).</summary>
    public string MentionFiscale { get; set; } = "";
    public string TexteConditions { get; set; } = "Les marchandises voyagent aux risques et périls du destinataire. Toute réclamation doit être faite à la livraison.";
    public string TextePied { get; set; } = "Merci de votre confiance.";
    public bool MontantEnLettres { get; set; } = true;
    public bool CadreSignature { get; set; } = true;
    public string PiedTicket { get; set; } = "Merci de votre visite. Les pièces électriques ne sont ni reprises ni échangées.";

    // Ticket 80 mm (éditeur simple, docs/11 §6) : pas de dessin libre, le papier est étroit.
    public bool TicketLogo { get; set; } = true;

    /// <summary>Lignes libres sous le nom du magasin (spécialités, horaires…).</summary>
    public string TicketEntete { get; set; } = "";
    public bool TicketAdresse { get; set; } = true;
    public bool TicketTelephone { get; set; } = true;
    public bool TicketNif { get; set; } = true;
    public bool TicketVendeur { get; set; } = true;
    public bool TicketClient { get; set; } = true;
    public bool TicketCodeArticle { get; set; } = true;

    /// <summary>Après une vente au comptoir : « Apercu », « Direct » (imprimante par défaut) ou « Rien ».</summary>
    public string ApresVente { get; set; } = "Apercu";
    public string? ImprimanteA4 { get; set; }
    public string? ImprimanteTicket { get; set; }
}

/// <summary>Décalage d'une imprimante qui imprime quelques millimètres à côté (docs/11 §7).</summary>
public sealed class CalibrationImprimante
{
    public string Imprimante { get; set; } = "";

    /// <summary>Millimètres vers la droite (négatif = vers la gauche).</summary>
    public double DecalageX { get; set; }

    /// <summary>Millimètres vers le bas (négatif = vers le haut).</summary>
    public double DecalageY { get; set; }
}

/// <summary>Calibrage des imprimantes A4 de ce magasin.</summary>
public sealed class CalibrationImpression
{
    public List<CalibrationImprimante> Imprimantes { get; set; } = [];

    /// <summary>Le calibrage de cette imprimante ; vide = aucun décalage.</summary>
    public CalibrationImprimante Pour(string? imprimante) =>
        Imprimantes.FirstOrDefault(i => string.Equals(i.Imprimante, imprimante ?? "", StringComparison.OrdinalIgnoreCase))
        ?? new CalibrationImprimante { Imprimante = imprimante ?? "" };
}

/// <summary>Réglages du stock et des emplacements (docs/09 §3, §5, §6).</summary>
public sealed class ReglagesStock
{
    /// <summary>
    /// Mode détaillé : la quantité de chaque article est suivie par emplacement (réserve, sol, 2e dépôt) et chaque
    /// déplacement est un transfert. Mode simple (par défaut) : tout le stock est à l'emplacement principal.
    /// </summary>
    public bool ModeDetaille { get; set; }

    /// <summary>Contrôle : stock resté en réception (REC) plus de N jours sans être rangé.</summary>
    public int JoursReception { get; set; } = 2;

    /// <summary>Contrôle : stock en quarantaine ou en consigne (QUA, CON) plus de N jours (à renvoyer au fournisseur).</summary>
    public int JoursQuarantaine { get; set; } = 30;

    /// <summary>Pièce lourde (kg) : à ranger au niveau 1–2 ou au sol.</summary>
    public decimal PoidsLourdKg { get; set; } = 25;
}

/// <summary>
/// Textes du certificat de garantie et des lettres de relance (docs/08 §3.12, §3.15). Les lettres peuvent contenir
/// {relance.montant}, {relance.date_limite}, {relance.delai}, {client.nom}.
/// </summary>
public sealed class ReglagesApresVente
{
    public string ConditionsGarantie { get; set; } =
        "La garantie couvre les défauts de fabrication de la pièce, à partir de la date d'achat et pour la durée indiquée, sur présentation " +
        "de ce certificat et du document de vente. Elle ne couvre pas l'usure normale, un montage incorrect, une mauvaise utilisation, " +
        "un accident ou une pièce modifiée. La pièce défectueuse est échangée ou remboursée après examen par le fournisseur ; " +
        "la main-d'œuvre et les frais de démontage ne sont pas pris en charge.";

    /// <summary>Délai accordé dans la lettre pour payer (jours).</summary>
    public int DelaiReglementJours { get; set; } = 8;

    /// <summary>Jours à attendre après une relance avant de proposer le niveau suivant.</summary>
    public int JoursEntreRelances { get; set; } = 15;

    /// <summary>Un document sans date d'échéance est considéré échu après ce nombre de jours.</summary>
    public int JoursSansEcheance { get; set; } = 30;

    public string ObjetNiveau1 { get; set; } = "Rappel de paiement";
    public string ObjetNiveau2 { get; set; } = "Relance : documents impayés";
    public string ObjetNiveau3 { get; set; } = "Mise en demeure de payer";

    public string TexteNiveau1 { get; set; } =
        "Madame, Monsieur,\n\nSauf erreur de notre part, les documents ci-dessous restent impayés à ce jour, pour un montant de {relance.montant} DA. " +
        "Il s'agit peut-être d'un simple oubli : nous vous remercions de bien vouloir régulariser avant le {relance.date_limite}.\n\n" +
        "Si votre règlement nous est parvenu entre-temps, merci de ne pas tenir compte de ce courrier.\n\n" +
        "Veuillez agréer, Madame, Monsieur, nos salutations distinguées.";

    public string TexteNiveau2 { get; set; } =
        "Madame, Monsieur,\n\nMalgré notre précédent rappel, les documents ci-dessous restent impayés pour un montant de {relance.montant} DA. " +
        "Nous vous demandons de régler cette somme au plus tard le {relance.date_limite}.\n\n" +
        "Sans règlement à cette date, nous serons contraints de suspendre les ventes à crédit sur votre compte.\n\n" +
        "Veuillez agréer, Madame, Monsieur, nos salutations distinguées.";

    public string TexteNiveau3 { get; set; } =
        "Madame, Monsieur,\n\nMalgré nos relances, la somme de {relance.montant} DA reste due au titre des documents ci-dessous.\n\n" +
        "Par la présente, nous vous mettons en demeure de nous la régler dans un délai de {relance.delai} jours, soit au plus tard le {relance.date_limite}. " +
        "À défaut, nous engagerons sans autre avis les procédures de recouvrement prévues par la loi, les frais restant à votre charge.\n\n" +
        "Veuillez agréer, Madame, Monsieur, nos salutations distinguées.";

    public string Objet(int niveau) => niveau switch { 1 => ObjetNiveau1, 2 => ObjetNiveau2, _ => ObjetNiveau3 };
    public string Texte(int niveau) => niveau switch { 1 => TexteNiveau1, 2 => TexteNiveau2, _ => TexteNiveau3 };
}
