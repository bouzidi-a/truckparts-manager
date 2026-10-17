namespace TruckParts.Domain.Entities;

/// <summary>Paramètre de l'application : une clé et sa valeur (JSON pour les sections).</summary>
public class Parametre
{
    public string Cle { get; set; } = "";
    public string? Valeur { get; set; }
}

/// <summary>Ligne du journal d'audit : qui a fait quoi, quand, sur quel poste.</summary>
public class JournalAudit
{
    public long Id { get; set; }
    public DateTime DateUtc { get; set; }
    public int? UtilisateurId { get; set; }
    public string NomUtilisateur { get; set; } = "";
    public string Action { get; set; } = "";
    public string Entite { get; set; } = "";
    public string? EntiteId { get; set; }
    public string? Details { get; set; }
    public string Poste { get; set; } = "";
}

/// <summary>Compteur de numérotation : un par type de document et par année (FA-2026-00001…).</summary>
public class Compteur : IVersionne
{
    public string TypeDocument { get; set; } = "";
    public int Version { get; set; }
    public int Annee { get; set; }
    public int Dernier { get; set; }
}

public static class AuditActions
{
    public const string Connexion = "Connexion";
    public const string EchecConnexion = "Échec de connexion";
    public const string Deconnexion = "Déconnexion";
    public const string PremierAdministrateur = "Création du premier administrateur";
    public const string UtilisateurCree = "Utilisateur créé";
    public const string UtilisateurModifie = "Utilisateur modifié";
    public const string MotDePasseReinitialise = "Mot de passe réinitialisé";
    public const string MotDePasseChange = "Mot de passe changé";
    public const string RoleModifie = "Droits du rôle modifiés";
    public const string ParametresModifies = "Paramètres modifiés";
    public const string SauvegardeCreee = "Sauvegarde créée";
    public const string RestaurationProgrammee = "Restauration programmée";
    public const string RestaurationAppliquee = "Restauration appliquée";
    public const string ArticleCree = "Article créé";
    public const string ArticleModifie = "Article modifié";
    public const string PrixModifies = "Prix modifiés";
    public const string StockAjuste = "Stock ajusté";
    public const string ArticlesImportes = "Articles importés";
    public const string ReferentielModifie = "Référentiel modifié";
    public const string EmplacementsCrees = "Emplacements créés";
    public const string EmplacementModifie = "Emplacement modifié";
    public const string ClientCree = "Client créé";
    public const string ClientModifie = "Client modifié";
    public const string ConditionsClientModifiees = "Conditions client modifiées";
    public const string FournisseurCree = "Fournisseur créé";
    public const string FournisseurModifie = "Fournisseur modifié";
    public const string SoldeInitialModifie = "Solde initial modifié";
    public const string TarifsModifies = "Tarifs par type de client modifiés";
    public const string TiersImportes = "Tiers importés";
    public const string DocumentValide = "Document validé";
    public const string DocumentAnnule = "Document annulé";
    public const string VenteSousCout = "Vente sous le prix de revient";
    public const string CreditDepasse = "Plafond de crédit dépassé";
    public const string ReglementEnregistre = "Règlement enregistré";
    public const string RemboursementEspeces = "Remboursement en espèces";
    public const string CaisseOuverte = "Caisse ouverte";
    public const string CaisseCloturee = "Caisse clôturée";
    public const string DepenseSaisie = "Dépense saisie";
    public const string ConsigneRetournee = "Consigne retournée";
    public const string ModeleCree = "Modèle d'impression créé";
    public const string ModeleModifie = "Modèle d'impression modifié";
    public const string ModeleSupprime = "Modèle d'impression supprimé";
    public const string ModeleImporte = "Modèle d'impression importé";
    public const string AchatValide = "Document d'achat validé";
    public const string CommandeCloturee = "Commande fournisseur clôturée";
    public const string ReglementFournisseur = "Règlement fournisseur";
    public const string BonSortie = "Bon de sortie";
    public const string InventaireValide = "Inventaire validé";
    public const string InventaireAnnule = "Inventaire annulé";
    public const string GarantieCreee = "Certificat de garantie créé";
    public const string RelanceEnvoyee = "Lettre de relance";
    public const string TransfertDepot = "Bon de transfert";
    public const string DepotCree = "Dépôt créé";
    public const string PassageReseau = "Passage en réseau";
    public const string FusionFiches = "Fiches fusionnées";
    public const string CatalogueFournisseur = "Catalogue fournisseur importé";
    public const string CopieExterne = "Copie hors du magasin";
    public const string RecetteCochee = "Mise en service";
}

/// <summary>Image partagée entre les postes (logo, images des modèles, photos d'articles) : une copie dans la base du serveur.</summary>
public class ImagePartagee
{
    public string Nom { get; set; } = "";
    public byte[] Contenu { get; set; } = [];
    public DateTime ModifieeLeUtc { get; set; }
}
