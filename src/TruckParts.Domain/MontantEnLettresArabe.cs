namespace TruckParts.Domain;

/// <summary>
/// Montant en toutes lettres en arabe, comme sur les factures des magasins algériens :
/// « خمسة وعشرون ألفا وثلاثمائة دينار جزائري وخمسون سنتيم ». Les unités se lisent avant les dizaines
/// (« خمسة وعشرون »), les groupes sont reliés par « و », et ألف / مليون / مليار prennent la forme qui suit
/// leur nombre (ألفان، ثلاثة آلاف، أحد عشر ألفا، مائة ألف).
/// </summary>
public static class MontantEnLettresArabe
{
    private static readonly string[] Unites =
    [
        "صفر", "واحد", "اثنان", "ثلاثة", "أربعة", "خمسة", "ستة", "سبعة", "ثمانية", "تسعة", "عشرة",
        "أحد عشر", "اثنا عشر", "ثلاثة عشر", "أربعة عشر", "خمسة عشر", "ستة عشر", "سبعة عشر", "ثمانية عشر", "تسعة عشر",
    ];

    private static readonly string[] Dizaines = ["", "عشرة", "عشرون", "ثلاثون", "أربعون", "خمسون", "ستون", "سبعون", "ثمانون", "تسعون"];

    private static readonly string[] Centaines = ["", "مائة", "مائتان", "ثلاثمائة", "أربعمائة", "خمسمائة", "ستمائة", "سبعمائة", "ثمانمائة", "تسعمائة"];

    /// <summary>(1, 2, 3 à 10, 11 à 99 et le reste) : ألف، ألفان، آلاف، ألفا، ألف.</summary>
    private static readonly (string Un, string Deux, string Pluriel, string Accusatif)[] Echelles =
    [
        ("ألف", "ألفان", "آلاف", "ألفا"),
        ("مليون", "مليونان", "ملايين", "مليونا"),
        ("مليار", "ملياران", "ملايير", "مليارا"),
    ];

    public const string Dinar = "دينار جزائري";
    public const string Centime = "سنتيم";

    public static string Ecrire(decimal montant)
    {
        if (montant < 0) return "ناقص " + Ecrire(-montant);
        var arrondi = Math.Round(montant, 2, MidpointRounding.AwayFromZero);
        var entier = (long)Math.Truncate(arrondi);
        var cts = (int)((arrondi - entier) * 100);

        var texte = entier switch
        {
            1 => $"{Dinar} واحد",
            2 => "ديناران جزائريان",
            _ => $"{Nombre(entier)} {Dinar}",
        };
        if (cts > 0) texte += $" و{Nombre(cts)} {Centime}";
        return texte;
    }

    /// <summary>Un nombre entier positif en lettres arabes.</summary>
    public static string Nombre(long n)
    {
        if (n < 0) return "ناقص " + Nombre(-n);
        if (n == 0) return Unites[0];
        var groupes = new List<string>();
        var milliards = n / 1_000_000_000;
        var millions = (int)(n / 1_000_000 % 1000);
        var milliers = (int)(n / 1000 % 1000);
        var reste = (int)(n % 1000);
        if (milliards > 0) groupes.Add(milliards >= 1000 ? $"{Nombre(milliards)} {Echelles[2].Un}" : Echelle((int)milliards, 2));
        if (millions > 0) groupes.Add(Echelle(millions, 1));
        if (milliers > 0) groupes.Add(Echelle(milliers, 0));
        if (reste > 0) groupes.Add(MoinsDeMille(reste));
        return string.Join(" و", groupes);
    }

    /// <summary>« ألف »، « ألفان »، « ثلاثة آلاف »، « أحد عشر ألفا »، « مائة ألف »، « مائة وخمسة آلاف ».</summary>
    private static string Echelle(int nombre, int rang)
    {
        var (un, deux, pluriel, accusatif) = Echelles[rang];
        if (nombre == 1) return un;
        if (nombre == 2) return deux;
        var mot = (nombre % 100) switch
        {
            >= 3 and <= 10 => pluriel,
            >= 11 and <= 99 => accusatif,
            _ => un,
        };
        return $"{MoinsDeMille(nombre)} {mot}";
    }

    /// <summary>De 1 à 999 : « ثلاثمائة وخمسة وعشرون ».</summary>
    private static string MoinsDeMille(int n)
    {
        var parties = new List<string>();
        if (n / 100 > 0) parties.Add(Centaines[n / 100]);
        var r = n % 100;
        if (r > 0)
        {
            if (r < 20) parties.Add(Unites[r]);
            else if (r % 10 == 0) parties.Add(Dizaines[r / 10]);
            else parties.Add($"{Unites[r % 10]} و{Dizaines[r / 10]}");
        }
        return string.Join(" و", parties);
    }
}
