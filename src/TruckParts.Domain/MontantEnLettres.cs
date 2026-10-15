namespace TruckParts.Domain;

/// <summary>
/// Montant écrit en toutes lettres pour les factures : « vingt-cinq mille trois cents dinars algériens et cinquante centimes ».
/// Règles classiques : « vingt et un », « quatre-vingts » mais « quatre-vingt-un », « deux cents » mais « deux cent un »,
/// « mille » invariable, « millions » au pluriel.
/// </summary>
public static class MontantEnLettres
{
    private static readonly string[] Unites =
    [
        "zéro", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "dix",
        "onze", "douze", "treize", "quatorze", "quinze", "seize", "dix-sept", "dix-huit", "dix-neuf",
    ];

    private static readonly string[] Dizaines = ["", "", "vingt", "trente", "quarante", "cinquante", "soixante"];

    public static string Ecrire(decimal montant, string devise = "dinars algériens", string devise1 = "dinar algérien", string centimes = "centimes")
    {
        if (montant < 0) return "moins " + Ecrire(-montant, devise, devise1, centimes);
        var arrondi = Math.Round(montant, 2, MidpointRounding.AwayFromZero);
        var entier = (long)Math.Truncate(arrondi);
        var cts = (int)((arrondi - entier) * 100);

        var texte = $"{Nombre(entier)} {(entier is 0 or 1 ? devise1 : devise)}";
        // « un million de dinars » : « de » après million(s) ou milliard(s) ronds.
        if (entier >= 1_000_000 && entier % 1_000_000 == 0) texte = $"{Nombre(entier)} de {devise}";
        if (cts > 0) texte += $" et {Nombre(cts)} {(cts == 1 ? "centime" : centimes)}";
        return texte;
    }

    /// <summary>Un nombre entier positif en lettres.</summary>
    public static string Nombre(long n)
    {
        if (n < 0) return "moins " + Nombre(-n);
        if (n == 0) return Unites[0];
        var parties = new List<string>();
        var milliards = n / 1_000_000_000;
        var millions = n / 1_000_000 % 1000;
        var milliers = n / 1000 % 1000;
        var reste = (int)(n % 1000);

        if (milliards > 0) parties.Add($"{Nombre(milliards)} milliard{(milliards > 1 ? "s" : "")}");
        if (millions > 0) parties.Add($"{Centaines((int)millions, false)} million{(millions > 1 ? "s" : "")}");
        if (milliers > 0) parties.Add(milliers == 1 ? "mille" : $"{Centaines((int)milliers, true)} mille");
        if (reste > 0) parties.Add(Centaines(reste, false));
        return string.Join(' ', parties);
    }

    /// <summary>De 1 à 999. Devant « mille », « cents » et « quatre-vingts » perdent leur s.</summary>
    private static string Centaines(int n, bool devantMille)
    {
        var c = n / 100;
        var r = n % 100;
        var texte = c switch
        {
            0 => "",
            1 => "cent",
            _ => $"{Unites[c]} cent{(r == 0 && !devantMille ? "s" : "")}",
        };
        if (r > 0) texte = (texte.Length > 0 ? texte + " " : "") + Dizaine(r, devantMille);
        return texte;
    }

    private static string Dizaine(int n, bool devantMille)
    {
        if (n < 20) return Unites[n];
        var d = n / 10;
        var u = n % 10;
        switch (d)
        {
            case 7: // soixante-dix… soixante et onze
                return u == 1 ? "soixante et onze" : $"soixante-{Unites[10 + u]}";
            case 8: // quatre-vingts, quatre-vingt-un
                return u == 0 ? (devantMille ? "quatre-vingt" : "quatre-vingts") : $"quatre-vingt-{Unites[u]}";
            case 9: // quatre-vingt-dix… quatre-vingt-dix-neuf
                return $"quatre-vingt-{Unites[10 + u]}";
            default:
                if (u == 0) return Dizaines[d];
                return u == 1 ? $"{Dizaines[d]} et un" : $"{Dizaines[d]}-{Unites[u]}";
        }
    }
}
