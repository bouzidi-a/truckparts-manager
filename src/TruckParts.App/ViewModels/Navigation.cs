using CommunityToolkit.Mvvm.ComponentModel;
using TruckParts.Domain;

namespace TruckParts.App.ViewModels;

/// <summary>Un module du menu de gauche. Sans TypeViewModel, il s'ouvre en « bientôt disponible ».</summary>
public sealed record ModuleDefinition(
    string Code,
    string Titre,
    string Glyphe,
    string Etape,
    string Description,
    Type? TypeViewModel = null,
    string? Permission = null,
    string? Raccourci = null)
{
    public bool Disponible => TypeViewModel is not null;
    public string Badge => Disponible ? Raccourci ?? "" : $"Étape {Etape}";
}

public sealed partial class SectionNavigation(string titre, IReadOnlyList<ModuleDefinition> modules, bool ouverte) : ObservableObject
{
    public string Titre { get; } = titre;
    public IReadOnlyList<ModuleDefinition> Modules { get; } = modules;

    [ObservableProperty] private bool _estOuverte = ouverte;
}

/// <summary>Tous les modules prévus (docs/03-modules.md), avec l'étape où ils arrivent.</summary>
public static class CatalogueModules
{
    public const string CodeTableauDeBord = "tableau-de-bord";

    public static IReadOnlyList<(string Section, bool Ouverte, ModuleDefinition[] Modules)> Sections { get; } =
    [
        ("", true,
        [
            new(CodeTableauDeBord, "Tableau de bord", "", "1", "Vue d'ensemble du magasin.", typeof(TableauDeBordViewModel)),
        ]),
        ("Ventes", true,
        [
            new("vente-comptoir", "Vente en comptoir", "", "4",
                "Vente rapide au comptoir : recherche par toutes les références, ticket, BL ou facture, encaissement.",
                typeof(VenteComptoirViewModel), Permissions.VentesVendre, "F2"),
            new("nouvel-arrivage", "Nouvel arrivage", "\uE896", "7",
                "Marchandise reçue d'un fournisseur : pièces déjà connues ou nouvelles (créées sur place), quantités et prix d'achat.",
                typeof(AchatEditeurViewModel), Permissions.AchatsGerer),
            new("devis", "Devis", "", "4", "Offres de prix avec date de validité, transformables en BL ou facture.", typeof(DevisViewModel), Permissions.VentesVendre),
            new("proformas", "Factures proforma", "", "4", "Factures proforma sans valeur comptable, numérotation PF.", typeof(ProformasViewModel), Permissions.VentesVendre),
            new("commandes-clients", "Commandes clients", "", "7", "Bons de commande clients : commande ferme, acompte, livraison et facture.",
                typeof(CommandesClientsViewModel), Permissions.VentesVendre),
            new("bons-livraison", "Bons de livraison", "", "4", "BL chiffrés ou non chiffrés, signés par le client ; facture récapitulative.", typeof(BonsLivraisonViewModel), Permissions.VentesVendre),
            new("factures", "Factures", "", "4", "Factures A4 (et récapitulatives), au modèle dessiné par le gérant.", typeof(FacturesViewModel), Permissions.VentesVendre),
            new("factures-acompte", "Factures d'acompte", "", "7", "Avances payées sur les commandes, déduites de la facture finale.",
                typeof(FacturesAcompteViewModel), Permissions.VentesVendre),
            new("avoirs", "Avoirs / Retours", "", "4", "Retours clients et factures d'avoir.", typeof(AvoirsViewModel), Permissions.VentesVendre),
            new("consignes", "Consignes", "", "4", "Pièces en échange standard : consigne encaissée et remboursée au retour de l'ancienne pièce.",
                typeof(ConsignesViewModel), Permissions.VentesVendre),
            new("garanties", "Garanties", "", "7", "Certificats de garantie des pièces vendues : numéro de série, durée, conditions.",
                typeof(GarantiesViewModel), Permissions.VentesVendre),
        ]),
        ("Achats", false,
        [
            new("commandes-fournisseurs", "Commandes fournisseurs", "", "5", "Bons de commande avec les références du fournisseur.",
                typeof(CommandesFournisseursViewModel), Permissions.AchatsGerer),
            new("receptions", "Réceptions", "", "5", "Réception des livraisons, frais d'approche, mise à jour du stock et du PMP.",
                typeof(ReceptionsViewModel), Permissions.AchatsGerer),
            new("factures-fournisseurs", "Factures fournisseurs", "", "5", "Factures reçues et rapprochement avec les réceptions.",
                typeof(FacturesFournisseursViewModel), Permissions.AchatsGerer),
            new("retours-fournisseurs", "Retours fournisseurs", "", "5", "Pièces défectueuses et consignes renvoyées au fournisseur.",
                typeof(RetoursFournisseursViewModel), Permissions.AchatsGerer),
        ]),
        ("Articles & Stock", false,
        [
            new("articles", "Articles", "", "2",
                "Catalogue des pièces : références OE (Renault, MAN, Volvo…), équivalences, véhicules compatibles, prix et stock.",
                typeof(ArticlesViewModel), Raccourci: "F3"),
            new("referentiels", "Familles, marques, véhicules", "", "2", "Familles de pièces, marques fabricants, marques et modèles de camions.",
                typeof(ReferentielsViewModel)),
            new("mouvements", "Mouvements de stock", "", "2", "Historique de chaque entrée et sortie de stock.", typeof(MouvementsViewModel)),
            new("emplacements", "Emplacements / Plan", "", "2", "Rayons, allées, travées, niveaux, casiers ; création en série et étiquettes de rayon.",
                typeof(EmplacementsViewModel)),
            new("rangement", "Plan et rangement", "", "6", "Plan du magasin, transferts entre emplacements, contrôles, suggestions de rangement, mode détaillé.",
                typeof(RangementViewModel)),
            new("transferts", "Transferts entre dépôts", "", "7", "Bons de transfert d'un dépôt à l'autre (deuxième magasin, entrepôt) et création des dépôts.",
                typeof(TransfertsViewModel), Permissions.InventaireGerer),
            new("etiquettes", "Étiquettes", "", "2", "Étiquettes articles et emplacements avec code-barres.", typeof(EtiquettesViewModel)),
            new("import-articles", "Import Excel des articles", "\uE8B5", "2",
                "Reprise de la liste d'articles existante depuis un fichier Excel, avec les emplacements.",
                typeof(ImportArticlesViewModel), Permissions.ArticlesImporter),
            new("reapprovisionnement", "Réapprovisionnement", "", "5", "Articles sous le stock minimum et commandes proposées.",
                typeof(ReapprovisionnementViewModel), Permissions.AchatsGerer),
            new("catalogues-fournisseurs", "Catalogues fournisseurs", "", "7", "Listes de prix des fournisseurs (Excel) : prix à jour, pièces manquantes, fournisseur le moins cher.",
                typeof(CataloguesFournisseursViewModel), Permissions.AchatsGerer),
            new("bons-sortie", "Bons de sortie", "", "5", "Sorties de stock sans vente : casse, perte, usage interne, échantillon.",
                typeof(BonsSortieViewModel), Permissions.StockSortie),
            new("inventaire", "Inventaire", "", "6", "Comptage par allée avec scanner et ajustements.",
                typeof(InventairesViewModel), Permissions.InventaireGerer),
        ]),
        ("Tiers", true,
        [
            new("clients", "Clients", "", "3", "Fiches clients, parc de camions, conditions de vente, plafond de crédit, soldes.",
                typeof(ClientsViewModel), Raccourci: "F4"),
            new("fournisseurs", "Fournisseurs", "", "3", "Fiches fournisseurs, articles fournis, soldes.",
                typeof(FournisseursViewModel), Raccourci: "F5"),
            new("import-tiers", "Import Excel clients / fournisseurs", "\uE8B5", "3",
                "Reprise des clients et fournisseurs existants depuis Excel, avec leurs soldes initiaux.",
                typeof(ImportTiersViewModel), Permissions.TiersConditions),
        ]),
        ("Trésorerie", false,
        [
            new("caisse", "Caisse", "", "4", "Ouverture, clôture et rapport Z de la caisse.", typeof(CaisseViewModel), Permissions.VentesVendre),
            new("reglements", "Règlements", "", "4", "Paiements des clients (partiels, plusieurs documents, chèques) et relevés de compte.", typeof(ReglementsViewModel), Permissions.VentesVendre),
            new("relances", "Relances", "", "7", "Clients en retard de paiement et lettres de relance (rappel, relance ferme, mise en demeure).",
                typeof(RelancesViewModel), Permissions.VentesVendre),
            new("reglements-fournisseurs", "Règlements fournisseurs", "", "5", "Paiements aux fournisseurs (espèces, chèques à échéance, virements) et ce qui leur est dû.",
                typeof(ReglementsFournisseursViewModel), Permissions.AchatsPayer),
            new("depenses", "Dépenses", "", "4", "Loyer, électricité, transport, salaires…", typeof(DepensesViewModel), Permissions.DepensesSaisir),
        ]),
        ("Rapports", false,
        [
            new("rapports", "Rapports", "", "6", "Ventes, marges, stock dormant, créances, valeur du stock.",
                typeof(RapportsViewModel), Permissions.RapportsConsulter),
        ]),
        ("Paramètres", true,
        [
            new("mise-en-service", "Mise en service", "", "7", "Démarrage du magasin : liste des étapes, contrôle des données reprises, chiffres d'ouverture.",
                typeof(MiseEnServiceViewModel), Permissions.ParametresModifier),
            new("societe", "Société", "", "1", "Identité du magasin imprimée sur les factures.",
                typeof(SocieteViewModel), Permissions.ParametresModifier),
            new("fiscalite", "Fiscalité", "", "1", "Pays, devise et régime fiscal (Algérie, sans TVA).",
                typeof(FiscaliteViewModel), Permissions.ParametresModifier),
            new("utilisateurs", "Utilisateurs", "", "1", "Comptes des employés.",
                typeof(UtilisateursViewModel), Permissions.UtilisateursGerer),
            new("roles", "Rôles et droits", "", "1", "Ce que chaque rôle a le droit de faire.",
                typeof(RolesViewModel), Permissions.UtilisateursGerer),
            new("modeles", "Modèles de documents", "", "4",
                "Allure des factures, BL, devis et tickets : modèle, couleur, police, titres, colonnes, textes (docs/11).",
                typeof(ModelesDocumentsViewModel), Permissions.ModelesModifier),
            new("audit", "Journal d'audit", "", "1", "Qui a fait quoi, quand, sur quel poste.",
                typeof(JournalAuditViewModel), Permissions.AuditConsulter),
            new("sauvegarde", "Sauvegarde", "", "1", "Sauvegardes automatiques et restauration.",
                typeof(SauvegardeViewModel), Permissions.SauvegardeGerer),
            new("poste", "Poste et base de données", "", "7", "Base locale ou serveur du magasin (plusieurs postes), postes connectés.",
                typeof(PosteViewModel), Permissions.ParametresModifier),
        ]),
    ];

    public static IEnumerable<ModuleDefinition> Tous => Sections.SelectMany(s => s.Modules);
}
