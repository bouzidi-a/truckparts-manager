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
        _ => type.ToString(),
    };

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
