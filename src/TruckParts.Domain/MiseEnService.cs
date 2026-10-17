namespace TruckParts.Domain;

/// <summary>Une étape de la mise en service du magasin ; <see cref="Module"/> = l'écran où on la fait.</summary>
public sealed record EtapeMiseEnService(string Code, string Groupe, string Titre, string Detail, string? Module = null);

/// <summary>
/// Liste de mise en service (étape 7) : préparation, reprise des données, essais de chaque étape par le gérant,
/// formation, puis bascule de l'ancien système. Les codes ne changent jamais (ils servent à garder ce qui est fait).
/// </summary>
public static class MiseEnService
{
    public const string Preparation = "1. Préparation";
    public const string Reprise = "2. Reprise des données";
    public const string Essais = "3. Essais en vrai";
    public const string Formation = "4. Formation";
    public const string Bascule = "5. Bascule";

    public static IReadOnlyList<EtapeMiseEnService> Etapes { get; } =
    [
        new("societe", Preparation, "Fiche du magasin complète",
            "Nom, adresse, téléphones, RC, NIF, NIS, article d'imposition, RIB : ils sont imprimés sur chaque facture.", "societe"),
        new("modele-facture", Preparation, "Modèle de facture fait",
            "Logo, en-tête, colonnes et textes comme la facture papier du magasin ; aperçu imprimé sur une vraie feuille A4.", "modeles"),
        new("imprimantes", Preparation, "Imprimantes choisies sur chaque poste",
            "Imprimante A4 et imprimante de tickets de chaque PC (chaque poste garde les siennes) ; calibrage si l'impression est décalée.", "modeles"),
        new("utilisateurs", Preparation, "Comptes des employés créés",
            "Un compte par personne avec le bon rôle (vendeur, magasinier, gérant) ; chacun change son mot de passe à la première connexion.", "utilisateurs"),
        new("sauvegarde", Preparation, "Sauvegarde hors du magasin et essai de restauration",
            "Copie hors du magasin activée (Google Drive, OneDrive ou clé USB), phrase secrète notée sur papier ; une restauration essayée une fois (sur un PC d'essai si possible).", "sauvegarde"),
        new("reseau", Preparation, "Postes en réseau (si plusieurs PC)",
            "Serveur préparé (Serveur\\PreparerServeur.ps1), données copiées sur le serveur, chaque poste branché (docs/13).", "poste"),

        new("import-articles", Reprise, "Articles repris",
            "Import Excel du catalogue : codes, désignations, références OE, prix, stock, emplacements.", "import-articles"),
        new("import-tiers", Reprise, "Clients et fournisseurs repris avec leur solde",
            "Import Excel des clients et fournisseurs, avec ce que chacun doit ou ce qu'on lui doit le jour de la reprise.", "import-tiers"),
        new("controle-donnees", Reprise, "Contrôle des données sans point « À corriger »",
            "Doublons fusionnés ou désactivés, prix de vente et coûts remplis, stocks négatifs corrigés.", "mise-en-service"),
        new("chiffres-ouverture", Reprise, "Chiffres d'ouverture identiques à l'ancien système",
            "Valeur du stock, total dû par les clients et total dû aux fournisseurs comparés à ceux de l'ancien logiciel ou des cahiers.", "mise-en-service"),
        new("inventaire-depart", Reprise, "Inventaire de départ",
            "Comptage du magasin (par allée si besoin) pour démarrer avec un stock juste.", "inventaire"),

        new("essai-vente", Essais, "Une vraie journée de ventes",
            "Tickets, BL, factures, encaissements, avoir ; rapport Z de la caisse juste en fin de journée.", "vente-comptoir"),
        new("essai-facture", Essais, "Facture papier refaite à l'identique",
            "Le modèle imprime la facture comme le carnet actuel, mentions légales comprises.", "modeles"),
        new("essai-achat", Essais, "Une vraie livraison fournisseur",
            "Commande, réception (partielle si besoin), étiquettes, rangement, facture fournisseur et règlement.", "receptions"),
        new("essai-chiffres", Essais, "Chiffres de fin de mois sans Excel",
            "Chiffre d'affaires, marge, ce que doivent les clients, valeur du stock.", "rapports"),
        new("essai-documents", Essais, "Documents de l'étape 7",
            "Commande client avec acompte puis facture ; facture rectificative ; certificat de garantie ; lettres de relance.", "commandes-clients"),
        new("essai-postes", Essais, "Deux postes en même temps (si plusieurs PC)",
            "La même pièce vendue sur deux postes : stock et numéros justes, chaque poste voit les ventes de l'autre.", "poste"),

        new("formation-vendeurs", Formation, "Vendeurs formés",
            "Recherche de pièce (code, référence OE, camion), vente, ticket, BL, facture, encaissement, crédit client, avoir, consigne."),
        new("formation-magasinier", Formation, "Magasinier formé",
            "Réception, étiquettes, rangement, transfert, bon de sortie, inventaire par allée.", "receptions"),
        new("formation-gerant", Formation, "Gérant formé",
            "Caisse et rapport Z, règlements, relances, rapports, droits des utilisateurs, sauvegarde, journal d'audit.", "rapports"),

        new("date-demarrage", Bascule, "Date de démarrage choisie",
            "Un jour calme ; tout le monde prévenu ; pas de livraison fournisseur prévue ce jour-là."),
        new("dernier-jour", Bascule, "Dernier jour de l'ancien système",
            "Ventes du jour saisies, stock et soldes clients / fournisseurs figés, puis repris (ou mis à jour) dans TruckParts."),
        new("premier-jour", Bascule, "Premier jour avec TruckParts",
            "Caisse ouverte avec le fond, première vente imprimée, sauvegarde du soir vérifiée.", "caisse"),
        new("ancien-arrete", Bascule, "Ancien système arrêté",
            "Gardé en lecture seule (ou sauvegardé) pour retrouver l'historique ; plus aucune saisie dedans."),
    ];

    public static EtapeMiseEnService? Trouver(string code) => Etapes.FirstOrDefault(e => e.Code == code);
}
