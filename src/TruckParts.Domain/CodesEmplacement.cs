namespace TruckParts.Domain;

/// <summary>Une adresse d'emplacement générée : code complet et ses parties.</summary>
public sealed record AdresseEmplacement(string Code, string Allee, string Travee, string? Niveau, string? Casier);

/// <summary>Une plage de numéros (de… à…), bornes comprises.</summary>
public readonly record struct Plage(int De, int A)
{
    public int Nombre => A >= De ? A - De + 1 : 0;
}

/// <summary>
/// Codes d'emplacement au format de docs/09 §2 : allée (lettre ou préfixe de zone), travée sur 2 chiffres,
/// niveau sur 1 chiffre compté depuis le sol, casier sur 2 chiffres. Ex. A-03-2-05.
/// </summary>
public static class CodesEmplacement
{
    public const int MaximumParSerie = 5000;

    /// <summary>Code saisi par l'utilisateur, mis en forme : majuscules, sans espaces.</summary>
    public static string Normaliser(string? code) =>
        string.Concat((code ?? "").Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>
    /// Forme simple d'un rayon de magasin : une lettre et un numéro à trois chiffres (« A019 »). « a19 », « A-19 »,
    /// « a 019 » deviennent « A019 » ; tout autre code (zones REC, CPT-01-3, anciens codes A-03-2-05) reste tel quel.
    /// </summary>
    public static string Simplifier(string? code)
    {
        var c = Normaliser(code);
        var m = System.Text.RegularExpressions.Regex.Match(c, @"^([A-Z])[-./]?(\d{1,3})$");
        return m.Success ? $"{m.Groups[1].Value}{int.Parse(m.Groups[2].Value):D3}" : c;
    }

    /// <summary>Le code tapé correspond-il à ce code enregistré (tel quel ou sous sa forme simple) ?</summary>
    public static bool Correspond(string codeEnregistre, string? saisie) =>
        string.Equals(codeEnregistre, Normaliser(saisie), StringComparison.OrdinalIgnoreCase)
        || string.Equals(codeEnregistre, Simplifier(saisie), StringComparison.OrdinalIgnoreCase);

    public static int Compter(Plage travees, Plage? niveaux, Plage? casiers) =>
        travees.Nombre * (niveaux?.Nombre ?? 1) * (casiers?.Nombre ?? 1);

    /// <summary>
    /// Toutes les adresses d'une série, dans l'ordre de parcours (travée, puis niveau, puis casier).
    /// Sans niveaux, les casiers sont ignorés (A-03). Renvoie une erreur si la série est invalide.
    /// </summary>
    public static Resultat<IReadOnlyList<AdresseEmplacement>> Generer(
        string allee, Plage travees, Plage? niveaux = null, Plage? casiers = null)
    {
        var a = Normaliser(allee).Trim('-');
        if (a.Length == 0) return Resultat<IReadOnlyList<AdresseEmplacement>>.Echec("Indiquez l'allée (ex. A) ou le préfixe de zone (ex. RES-B).");
        // Une lettre et des numéros seulement : rayons simples A001, A002… (jusqu'à 999).
        if (niveaux is null && a.Length == 1 && char.IsAsciiLetter(a[0]))
        {
            if (travees.De < 0 || travees.A > 999 || travees.Nombre == 0)
                return Resultat<IReadOnlyList<AdresseEmplacement>>.Echec("Les numéros vont de 000 à 999, le premier avant le dernier.");
            if (travees.Nombre > MaximumParSerie)
                return Resultat<IReadOnlyList<AdresseEmplacement>>.Echec($"Cette série ferait {travees.Nombre} emplacements ; le maximum est {MaximumParSerie} à la fois.");
            var simples = new List<AdresseEmplacement>(travees.Nombre);
            for (var t = travees.De; t <= travees.A; t++)
                simples.Add(new($"{a}{t:D3}", a, t.ToString("D3"), null, null));
            return Resultat<IReadOnlyList<AdresseEmplacement>>.Succes(simples);
        }
        if (travees.De < 0 || travees.A > 99 || travees.Nombre == 0)
            return Resultat<IReadOnlyList<AdresseEmplacement>>.Echec("Les travées vont de 00 à 99, la première avant la dernière.");
        if (niveaux is { } n && (n.De < 0 || n.A > 9 || n.Nombre == 0))
            return Resultat<IReadOnlyList<AdresseEmplacement>>.Echec("Les niveaux vont de 0 à 9 (1 = le plus bas), le premier avant le dernier.");
        if (casiers is { } c && (c.De < 0 || c.A > 99 || c.Nombre == 0))
            return Resultat<IReadOnlyList<AdresseEmplacement>>.Echec("Les casiers vont de 00 à 99, le premier avant le dernier.");
        if (niveaux is null) casiers = null;

        var total = Compter(travees, niveaux, casiers);
        if (total > MaximumParSerie)
            return Resultat<IReadOnlyList<AdresseEmplacement>>.Echec($"Cette série ferait {total} emplacements ; le maximum est {MaximumParSerie} à la fois.");

        var adresses = new List<AdresseEmplacement>(total);
        for (var t = travees.De; t <= travees.A; t++)
        {
            var travee = t.ToString("D2");
            if (niveaux is not { } plageNiveaux)
            {
                adresses.Add(new($"{a}-{travee}", a, travee, null, null));
                continue;
            }
            for (var nv = plageNiveaux.De; nv <= plageNiveaux.A; nv++)
            {
                var niveau = nv.ToString();
                if (casiers is not { } plageCasiers)
                {
                    adresses.Add(new($"{a}-{travee}-{niveau}", a, travee, niveau, null));
                    continue;
                }
                for (var cs = plageCasiers.De; cs <= plageCasiers.A; cs++)
                {
                    var casier = cs.ToString("D2");
                    adresses.Add(new($"{a}-{travee}-{niveau}-{casier}", a, travee, niveau, casier));
                }
            }
        }
        return Resultat<IReadOnlyList<AdresseEmplacement>>.Succes(adresses);
    }
}
