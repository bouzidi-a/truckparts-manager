using System.Globalization;
using ClosedXML.Excel;
using TruckParts.Domain;

namespace TruckParts.Services.Excel;

/// <summary>Une colonne qu'un import sait lire, avec les en-têtes acceptés (comparés sans accents ni espaces).</summary>
public sealed record ColonneImport(string Cle, string EnTete, string Exemple, params string[] Synonymes);

/// <summary>Une ligne de données du fichier : son numéro dans Excel et la valeur de chaque colonne reconnue.</summary>
public sealed record LigneExcel(int Numero, IReadOnlyDictionary<string, XLCellValue> Valeurs)
{
    public string? Texte(string cle) => Valeurs.TryGetValue(cle, out var v) ? LecteurExcel.Texte(v) : null;
    public bool AValeur(string cle) => Texte(cle) is not null;
}

public sealed record FeuilleLue(IReadOnlyList<LigneExcel> Lignes, IReadOnlyList<string> ColonnesReconnues, IReadOnlyList<string> ColonnesIgnorees);

/// <summary>
/// Lecture des fichiers Excel d'import (articles, clients, fournisseurs) : trouve la ligne d'en-têtes,
/// reconnaît les colonnes par leurs noms usuels, saute les lignes vides. Le fichier peut rester ouvert dans Excel.
/// </summary>
public static class LecteurExcel
{
    public static Resultat<FeuilleLue> Lire(string chemin, IReadOnlyList<ColonneImport> colonnes, IReadOnlyList<string> clesEnTete, int maximumLignes)
    {
        if (!File.Exists(chemin)) return Resultat<FeuilleLue>.Echec("Fichier introuvable.");
        if (!Path.GetExtension(chemin).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return Resultat<FeuilleLue>.Echec("Le fichier doit être au format Excel .xlsx (dans Excel : Fichier › Enregistrer sous › Classeur Excel).");
        try
        {
            using var flux = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var classeur = new XLWorkbook(flux);
            return Lire(classeur.Worksheets.First(), colonnes, clesEnTete, maximumLignes);
        }
        catch (IOException ex)
        {
            return Resultat<FeuilleLue>.Echec($"Impossible de lire le fichier : {ex.Message}");
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or ArgumentException)
        {
            return Resultat<FeuilleLue>.Echec("Ce fichier n'est pas un classeur Excel valide.");
        }
    }

    private static Resultat<FeuilleLue> Lire(IXLWorksheet feuille, IReadOnlyList<ColonneImport> colonnes, IReadOnlyList<string> clesEnTete, int maximumLignes)
    {
        var derniereLigne = feuille.LastRowUsed()?.RowNumber() ?? 0;
        var derniereColonne = feuille.LastColumnUsed()?.ColumnNumber() ?? 0;
        if (derniereLigne == 0) return Resultat<FeuilleLue>.Echec("La première feuille du fichier est vide.");

        // La ligne d'en-têtes est la première (parmi les 10 premières) qui contient une des colonnes principales.
        Dictionary<int, ColonneImport>? trouvees = null;
        var ligneEnTetes = 0;
        List<string> ignorees = [];
        for (var r = 1; r <= Math.Min(10, derniereLigne) && trouvees is null; r++)
        {
            var candidates = new Dictionary<int, ColonneImport>();
            var autres = new List<string>();
            for (var c = 1; c <= derniereColonne; c++)
            {
                var texte = Texte(feuille.Cell(r, c).Value);
                if (texte is null) continue;
                var cle = Normalisation.Cle(texte);
                var colonne = colonnes.FirstOrDefault(col => col.Synonymes.Contains(cle));
                if (colonne is not null && candidates.Values.All(v => v.Cle != colonne.Cle)) candidates[c] = colonne;
                else autres.Add(texte);
            }
            if (candidates.Values.Any(v => clesEnTete.Contains(v.Cle)))
            {
                trouvees = candidates;
                ligneEnTetes = r;
                ignorees = autres;
            }
        }
        if (trouvees is null)
        {
            var noms = clesEnTete.Select(c => $"« {colonnes.First(col => col.Cle == c).EnTete} »");
            return Resultat<FeuilleLue>.Echec(
                $"Aucune ligne d'en-têtes trouvée : la première ligne doit contenir au moins {string.Join(" ou ", noms)}. Utilisez le modèle Excel proposé.");
        }
        if (derniereLigne - ligneEnTetes > maximumLignes)
            return Resultat<FeuilleLue>.Echec($"Le fichier dépasse {maximumLignes} lignes : découpez-le en plusieurs fichiers.");

        var lignes = new List<LigneExcel>();
        for (var r = ligneEnTetes + 1; r <= derniereLigne; r++)
        {
            var valeurs = trouvees.ToDictionary(kv => kv.Value.Cle, kv => feuille.Cell(r, kv.Key).Value);
            if (valeurs.Values.All(v => Texte(v) is null)) continue;
            lignes.Add(new LigneExcel(r, valeurs));
        }
        return Resultat<FeuilleLue>.Succes(new FeuilleLue(lignes, trouvees.Values.Select(c => c.Cle).ToList(), ignorees));
    }

    /// <summary>Crée un fichier Excel vide avec les bons en-têtes et une ligne d'exemple.</summary>
    public static void CreerModele(string chemin, string nomFeuille, IReadOnlyList<ColonneImport> colonnes)
    {
        using var classeur = new XLWorkbook();
        var feuille = classeur.Worksheets.Add(nomFeuille);
        for (var i = 0; i < colonnes.Count; i++)
        {
            feuille.Cell(1, i + 1).Value = colonnes[i].EnTete;
            feuille.Cell(2, i + 1).Value = colonnes[i].Exemple;
        }
        feuille.Row(1).Style.Font.Bold = true;
        feuille.Row(2).Style.Font.Italic = true;
        feuille.Columns().AdjustToContents();
        classeur.SaveAs(chemin);
    }

    /// <summary>Texte d'une cellule (les nombres entiers gardent tous leurs chiffres : 7420541379).</summary>
    public static string? Texte(XLCellValue valeur)
    {
        string? texte = valeur.Type switch
        {
            XLDataType.Blank => null,
            XLDataType.Number => valeur.GetNumber().ToString("0.##########", CultureInfo.InvariantCulture),
            XLDataType.Text => valeur.GetText(),
            XLDataType.Boolean => valeur.GetBoolean() ? "Oui" : "Non",
            XLDataType.DateTime => valeur.GetDateTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            _ => valeur.ToString(CultureInfo.InvariantCulture),
        };
        return string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();
    }

    public static decimal? Nombre(XLCellValue valeur) =>
        valeur.Type == XLDataType.Number ? Math.Round((decimal)valeur.GetNumber(), 3) : LireNombre(Texte(valeur));

    /// <summary>Lit « 1 250,50 », « 1250.50 », « 1.250,50 », « 2 400 DA », « -500 ».</summary>
    public static decimal? LireNombre(string? texte)
    {
        if (string.IsNullOrWhiteSpace(texte)) return null;
        var t = new string(texte.Where(c => !char.IsWhiteSpace(c) && c != ' ' && c != ' ').ToArray()).ToUpperInvariant();
        foreach (var suffixe in new[] { "DZD", "DA" })
            if (t.EndsWith(suffixe)) t = t[..^suffixe.Length];
        var virgule = t.LastIndexOf(',');
        var point = t.LastIndexOf('.');
        if (virgule >= 0 && point >= 0)
            t = virgule > point ? t.Replace(".", "").Replace(',', '.') : t.Replace(",", "");
        else if (virgule >= 0)
            t = t.Replace(',', '.');
        return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d)
            ? Math.Round(d, 3) : null;
    }

    /// <summary>Oui / non écrit à la main (« oui », « x », « 1 », « vrai »…). Null si la cellule est vide ou illisible.</summary>
    public static bool? LireOuiNon(string? texte)
    {
        var cle = Normalisation.Cle(texte);
        if (cle.Length == 0) return null;
        if (cle is "OUI" or "O" or "X" or "1" or "VRAI" or "YES" or "Y") return true;
        if (cle is "NON" or "N" or "0" or "FAUX" or "NO") return false;
        return null;
    }
}
