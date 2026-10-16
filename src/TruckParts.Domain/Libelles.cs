using TruckParts.Domain.Entities;

namespace TruckParts.Domain;

/// <summary>Une valeur de liste et son texte affiché (pour les listes déroulantes).</summary>
public sealed record Choix<T>(T Valeur, string Libelle)
{
    public override string ToString() => Libelle;
}

/// <summary>Textes français des valeurs fixes, à l'écran et dans les fichiers Excel.</summary>
public static class Libelles
{
    public static string Etat(EtatArticle etat) => etat switch
    {
        EtatArticle.Neuf => "Neuf",
        EtatArticle.EchangeStandard => "Échange standard",
        EtatArticle.Occasion => "Occasion",
        _ => etat.ToString(),
    };

    public static string Reference(TypeReference type) => type switch
    {
        TypeReference.OE => "OE (constructeur)",
        TypeReference.Aftermarket => "Aftermarket",
        TypeReference.Fournisseur => "Fournisseur",
        TypeReference.Ancienne => "Ancienne référence",
        _ => type.ToString(),
    };

    public static string Zone(TypeZone type) => type switch
    {
        TypeZone.Rayonnage => "Rayonnage",
        TypeZone.Comptoir => "Comptoir",
        TypeZone.Sol => "Sol / vrac",
        TypeZone.Exterieur => "Extérieur",
        TypeZone.Huiles => "Huiles",
        TypeZone.Reserve => "Réserve",
        TypeZone.Reception => "Réception",
        TypeZone.Quarantaine => "Quarantaine",
        TypeZone.Consignes => "Consignes",
        _ => type.ToString(),
    };

    public static string Mouvement(TypeMouvement type) => type switch
    {
        TypeMouvement.StockInitial => "Stock initial",
        TypeMouvement.Achat => "Achat",
        TypeMouvement.Vente => "Vente",
        TypeMouvement.RetourClient => "Retour client",
        TypeMouvement.RetourFournisseur => "Retour fournisseur",
        TypeMouvement.Ajustement => "Ajustement",
        TypeMouvement.Inventaire => "Inventaire",
        TypeMouvement.Casse => "Casse",
        TypeMouvement.Transfert => "Transfert",
        TypeMouvement.Sortie => "Sortie",
        _ => type.ToString(),
    };

    public static string Client(TypeClient type) => type switch
    {
        TypeClient.Particulier => "Particulier / chauffeur",
        TypeClient.Garage => "Garage / atelier",
        TypeClient.Transporteur => "Transporteur / flotte",
        TypeClient.Revendeur => "Revendeur",
        _ => type.ToString(),
    };

    public static string Niveau(NiveauPrix niveau) => niveau switch
    {
        NiveauPrix.Detail => "Prix détail",
        NiveauPrix.Garage => "Prix garage",
        NiveauPrix.Revendeur => "Prix revendeur",
        _ => niveau.ToString(),
    };

    public static IReadOnlyList<Choix<TypeClient>> TypesClient { get; } =
        Enum.GetValues<TypeClient>().Select(t => new Choix<TypeClient>(t, Client(t))).ToList();

    public static IReadOnlyList<Choix<NiveauPrix>> NiveauxPrix { get; } =
        Enum.GetValues<NiveauPrix>().Select(n => new Choix<NiveauPrix>(n, Niveau(n))).ToList();

    /// <summary>Lit un type de client écrit à la main (« garage », « Transport », « grossiste »…).</summary>
    public static TypeClient? LireTypeClient(string? texte)
    {
        var cle = Normalisation.Cle(texte);
        if (cle.Length == 0) return null;
        if (cle.StartsWith("PART") || cle.StartsWith("CHAUF")) return TypeClient.Particulier;
        if (cle.StartsWith("GAR") || cle.StartsWith("ATEL") || cle.StartsWith("MECA")) return TypeClient.Garage;
        if (cle.StartsWith("TRANS") || cle.StartsWith("FLOT")) return TypeClient.Transporteur;
        if (cle.StartsWith("REV") || cle.StartsWith("GROS")) return TypeClient.Revendeur;
        return null;
    }

    /// <summary>Lit un niveau de prix écrit à la main (« détail », « garage », « revendeur », « gros »).</summary>
    public static NiveauPrix? LireNiveauPrix(string? texte)
    {
        var cle = Normalisation.Cle(texte).Replace("PRIX", "");
        if (cle.Length == 0) return null;
        if (cle.StartsWith("DET")) return NiveauPrix.Detail;
        if (cle.StartsWith("GAR")) return NiveauPrix.Garage;
        if (cle.StartsWith("REV") || cle.StartsWith("GROS")) return NiveauPrix.Revendeur;
        return null;
    }

    public static string Document(TypeDocument type) => type switch
    {
        TypeDocument.Ticket => "Ticket",
        TypeDocument.Devis => "Devis",
        TypeDocument.Proforma => "Facture proforma",
        TypeDocument.BonLivraison => "Bon de livraison",
        TypeDocument.Facture => "Facture",
        TypeDocument.Avoir => "Facture d'avoir",
        TypeDocument.RetourConsigne => "Retour de consigne",
        TypeDocument.CommandeClient => "Bon de commande client",
        TypeDocument.FactureAcompte => "Facture d'acompte",
        _ => type.ToString(),
    };

    public static string Statut(StatutDocument statut) => statut switch
    {
        StatutDocument.Brouillon => "Brouillon",
        StatutDocument.EnAttente => "En attente",
        StatutDocument.Valide => "Validé",
        StatutDocument.Annule => "Annulé",
        _ => statut.ToString(),
    };

    public static string Mode(ModePaiement mode) => mode switch
    {
        ModePaiement.Especes => "Espèces",
        ModePaiement.Cheque => "Chèque",
        ModePaiement.Virement => "Virement",
        ModePaiement.Carte => "Carte",
        _ => mode.ToString(),
    };

    public static IReadOnlyList<Choix<ModePaiement>> ModesPaiement { get; } =
        Enum.GetValues<ModePaiement>().Select(m => new Choix<ModePaiement>(m, Mode(m))).ToList();

    public static IReadOnlyList<Choix<TypeDocument>> TypesDocument { get; } =
        Enum.GetValues<TypeDocument>().Select(t => new Choix<TypeDocument>(t, Document(t))).ToList();

    public static IReadOnlyList<string> CategoriesDepense { get; } =
        ["Loyer", "Électricité / eau / gaz", "Téléphone / internet", "Transport", "Salaires", "Carburant", "Entretien", "Fournitures", "Impôts et taxes", "Divers"];

    public static IReadOnlyList<Choix<EtatArticle>> Etats { get; } =
        Enum.GetValues<EtatArticle>().Select(e => new Choix<EtatArticle>(e, Etat(e))).ToList();

    public static IReadOnlyList<Choix<TypeReference>> TypesReference { get; } =
        Enum.GetValues<TypeReference>().Select(t => new Choix<TypeReference>(t, Reference(t))).ToList();

    public static IReadOnlyList<Choix<TypeZone>> TypesZone { get; } =
        Enum.GetValues<TypeZone>().Select(t => new Choix<TypeZone>(t, Zone(t))).ToList();

    public static IReadOnlyList<Choix<TypeMouvement>> TypesMouvement { get; } =
        Enum.GetValues<TypeMouvement>().Select(t => new Choix<TypeMouvement>(t, Mouvement(t))).ToList();

    /// <summary>Lit un état écrit à la main (« neuf », « Échange std », « ES », « occasion »…).</summary>
    public static EtatArticle? LireEtat(string? texte)
    {
        var cle = Normalisation.Cle(texte);
        if (cle.Length == 0) return null;
        if (cle.StartsWith("NEU") || cle == "N") return EtatArticle.Neuf;
        if (cle.StartsWith("ECH") || cle == "ES" || cle.StartsWith("REC") || cle.StartsWith("REMAN")) return EtatArticle.EchangeStandard;
        if (cle.StartsWith("OCC") || cle == "O" || cle.StartsWith("USAG")) return EtatArticle.Occasion;
        return null;
    }
}
