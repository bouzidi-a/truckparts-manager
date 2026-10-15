using TruckParts.Domain.Entities;

namespace TruckParts.Domain;

public sealed record PermissionInfo(string Code, string Libelle, string Groupe);

/// <summary>Droits que l'on peut donner à un rôle. Le rôle Administrateur les a tous, toujours.</summary>
public static class Permissions
{
    public const string UtilisateursGerer = "utilisateurs.gerer";
    public const string ParametresModifier = "parametres.modifier";
    public const string ModelesModifier = "modeles.modifier";
    public const string AuditConsulter = "audit.consulter";
    public const string SauvegardeGerer = "sauvegarde.gerer";
    public const string PrixAchatVoir = "prix_achat.voir";
    public const string VendreSousCout = "ventes.sous_cout";
    public const string CreditDepasser = "credit.depasser";
    public const string DocumentsAnnuler = "documents.annuler";
    public const string StockAjuster = "stock.ajuster";
    public const string ArticlesGerer = "articles.gerer";
    public const string ArticlesImporter = "articles.importer";
    public const string TiersGerer = "tiers.gerer";
    public const string TiersConditions = "tiers.conditions";
    public const string VentesVendre = "ventes.vendre";
    public const string RembourserEspeces = "ventes.rembourser_especes";
    public const string DepensesSaisir = "caisse.depenses";
    public const string AchatsGerer = "achats.gerer";
    public const string AchatsPayer = "achats.payer";
    public const string StockSortie = "stock.sortie";
    public const string RapportsConsulter = "rapports.consulter";
    public const string InventaireGerer = "inventaire.gerer";

    public static IReadOnlyList<PermissionInfo> Toutes { get; } =
    [
        new(UtilisateursGerer, "Gérer les utilisateurs et les rôles", "Administration"),
        new(ParametresModifier, "Modifier les paramètres (société, fiscalité)", "Administration"),
        new(ModelesModifier, "Modifier les modèles d'impression", "Administration"),
        new(AuditConsulter, "Consulter le journal d'audit", "Administration"),
        new(SauvegardeGerer, "Gérer les sauvegardes et restaurations", "Administration"),
        new(PrixAchatVoir, "Voir les prix d'achat et les marges", "Ventes"),
        new(VendreSousCout, "Vendre en dessous du prix de revient", "Ventes"),
        new(CreditDepasser, "Dépasser le plafond de crédit d'un client", "Ventes"),
        new(DocumentsAnnuler, "Annuler des documents validés (par avoir)", "Ventes"),
        new(VentesVendre, "Vendre : tickets, devis, BL, factures, encaissements", "Ventes"),
        new(RembourserEspeces, "Rembourser un client en espèces (avoir, consigne)", "Ventes"),
        new(DepensesSaisir, "Saisir les dépenses du magasin", "Caisse"),
        new(AchatsGerer, "Commandes, réceptions, factures et retours fournisseurs", "Achats"),
        new(AchatsPayer, "Payer les fournisseurs", "Achats"),
        new(StockAjuster, "Ajuster le stock (casse, inventaire)", "Stock"),
        new(StockSortie, "Faire des bons de sortie (casse, perte, usage interne)", "Stock"),
        new(InventaireGerer, "Faire les inventaires (comptage) et les transferts d'emplacement", "Stock"),
        new(RapportsConsulter, "Consulter les rapports (ventes, stock, créances…)", "Rapports"),
        new(ArticlesGerer, "Créer et modifier les articles, familles, marques et emplacements", "Stock"),
        new(ArticlesImporter, "Importer des articles depuis Excel", "Stock"),
        new(TiersGerer, "Créer et modifier les clients et fournisseurs", "Tiers"),
        new(TiersConditions, "Modifier les conditions des clients (prix, remise, plafond, blocage), les soldes initiaux et importer les tiers", "Tiers"),
    ];

    /// <summary>Droits donnés par défaut à chaque rôle à la création de la base.</summary>
    public static IReadOnlyList<string> ParDefaut(string roleCode) => roleCode switch
    {
        RoleCodes.Admin => Toutes.Select(p => p.Code).ToList(),
        RoleCodes.Gerant => Toutes.Select(p => p.Code).Where(c => c != UtilisateursGerer).ToList(),
        RoleCodes.Vendeur => [TiersGerer, VentesVendre],
        RoleCodes.Magasinier => [StockAjuster, ArticlesGerer, TiersGerer, AchatsGerer, InventaireGerer],
        _ => [],
    };
}
