using ClosedXML.Excel;

namespace TruckParts.Services.Rapports;

/// <summary>Export d'un rapport en classeur Excel (docs/03 M9) : titre, période, tableau avec de vrais nombres et la ligne de total.</summary>
public static class ExportRapport
{
    public static void VersExcel(TableauRapport rapport, string chemin, string? magasin = null)
    {
        using var classeur = new XLWorkbook();
        var feuille = classeur.Worksheets.Add(NomFeuille(rapport.Titre));
        var ligne = 1;
        feuille.Cell(ligne, 1).Value = rapport.Titre;
        feuille.Cell(ligne, 1).Style.Font.Bold = true;
        feuille.Cell(ligne, 1).Style.Font.FontSize = 14;
        ligne++;
        feuille.Cell(ligne++, 1).Value = string.IsNullOrWhiteSpace(magasin) ? rapport.Periode : $"{magasin} — {rapport.Periode}";
        if (!string.IsNullOrWhiteSpace(rapport.Note)) feuille.Cell(ligne++, 1).Value = rapport.Note;
        ligne++;

        var entete = ligne;
        for (var c = 0; c < rapport.Colonnes.Count; c++)
        {
            var cellule = feuille.Cell(ligne, c + 1);
            cellule.Value = rapport.Colonnes[c].Titre;
            cellule.Style.Font.Bold = true;
            cellule.Style.Fill.BackgroundColor = XLColor.FromHtml("#185FA5");
            cellule.Style.Font.FontColor = XLColor.White;
        }
        ligne++;
        foreach (var r in rapport.Lignes) Ecrire(feuille, ligne++, rapport.Colonnes, r);
        if (rapport.Total is { } total)
        {
            Ecrire(feuille, ligne, rapport.Colonnes, total);
            feuille.Row(ligne).Style.Font.Bold = true;
            feuille.Range(ligne, 1, ligne, rapport.Colonnes.Count).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        }
        if (rapport.Lignes.Count > 0) feuille.Range(entete, 1, entete + rapport.Lignes.Count, rapport.Colonnes.Count).SetAutoFilter();
        feuille.SheetView.FreezeRows(entete);
        feuille.Columns(1, rapport.Colonnes.Count).AdjustToContents(entete, ligne, 8, 60);
        classeur.SaveAs(chemin);
    }

    /// <summary>Le rapport à imprimer sur A4 avec le moteur des modèles : en-tête du magasin, titre, période, tableau qui continue sur plusieurs pages.</summary>
    public static (Domain.Impression.ModeleContenu Modele, Impression.DonneesImpression Donnees) PourImpression(TableauRapport rapport, Domain.Parametres.SocieteInfo societe)
    {
        var m = new Domain.Impression.ModeleContenu { Page = { TaillePolice = 8.5 } };
        var e = m.Elements;
        e.Add(new() { Type = Domain.Impression.TypeElement.Texte, Nom = "Magasin", Texte = "{magasin.nom}", X = 10, Y = 10, Largeur = 120, Hauteur = 6, Taille = 11, Gras = true, Couleur = "#185FA5" });
        e.Add(new() { Type = Domain.Impression.TypeElement.Texte, Nom = "Date", Texte = "Imprimé le {date.impression}", X = 130, Y = 10, Largeur = 70, Hauteur = 5, Alignement = Domain.Impression.AlignementTexte.Droite, Couleur = "#5F6670" });
        e.Add(new() { Type = Domain.Impression.TypeElement.Texte, Nom = "Titre", Texte = rapport.Titre.ToUpperInvariant(), X = 10, Y = 17, Largeur = 190, Hauteur = 8, Taille = 15, Gras = true, AjusterTaille = true, Visibilite = Domain.Impression.VisibilitePage.PremierePage });
        e.Add(new() { Type = Domain.Impression.TypeElement.Texte, Nom = "Période", Texte = rapport.Periode + (string.IsNullOrWhiteSpace(rapport.Note) ? "" : "\n" + rapport.Note), X = 10, Y = 25, Largeur = 190, Hauteur = 9, Couleur = "#5F6670", Visibilite = Domain.Impression.VisibilitePage.PremierePage });
        var tableau = new Domain.Impression.ElementModele
        {
            Type = Domain.Impression.TypeElement.Tableau, Nom = "Tableau", X = 10, Y = 36, Largeur = 190, Hauteur = 245, YSuite = 18, HauteurLigne = 5, HauteurEntete = 6,
            FondEntete = "#185FA5", CouleurEntete = "#FFFFFF", FondAlterne = "#F1F4F8", Bordures = Domain.Impression.BorduresTableau.Horizontales,
        };
        for (var c = 0; c < rapport.Colonnes.Count; c++)
        {
            var col = rapport.Colonnes[c];
            tableau.Colonnes.Add(new Domain.Impression.ColonneTableau
            {
                Champ = $"c{c}", Titre = col.Titre, Largeur = col.Largeur,
                Alignement = col.Format is FormatValeur.Texte or FormatValeur.Date ? Domain.Impression.AlignementTexte.Gauche : Domain.Impression.AlignementTexte.Droite,
            });
        }
        e.Add(tableau);
        e.Add(new() { Type = Domain.Impression.TypeElement.Texte, Nom = "Page", Texte = "Page {page} / {pages}", X = 150, Y = 283, Largeur = 50, Hauteur = 4, Taille = 7, Alignement = Domain.Impression.AlignementTexte.Droite, Couleur = "#5F6670" });

        var donnees = new Impression.DonneesImpression();
        donnees.Valeurs["magasin.nom"] = societe.RaisonSociale;
        donnees.Valeurs["date.impression"] = Impression.FormatImpression.Date(DateTime.UtcNow) + " " + Impression.FormatImpression.Heure(DateTime.UtcNow);
        foreach (var r in rapport.Total is { } t ? rapport.Lignes.Append(t) : rapport.Lignes)
        {
            var champs = new Dictionary<string, string>();
            for (var c = 0; c < rapport.Colonnes.Count && c < r.Count; c++) champs[$"c{c}"] = Texte(r[c], rapport.Colonnes[c].Format);
            donnees.Lignes.Add(new Impression.LigneImpression(champs, 0));
        }
        return (m, donnees);
    }

    private static void Ecrire(IXLWorksheet feuille, int ligne, IReadOnlyList<ColonneRapport> colonnes, IReadOnlyList<object?> valeurs)
    {
        for (var c = 0; c < colonnes.Count && c < valeurs.Count; c++)
        {
            var cellule = feuille.Cell(ligne, c + 1);
            switch (valeurs[c])
            {
                case null:
                    break;
                case decimal d:
                    cellule.Value = d;
                    cellule.Style.NumberFormat.Format = colonnes[c].Format switch
                    {
                        FormatValeur.Montant => "#,##0.00",
                        FormatValeur.Pourcentage => "0.0\" %\"",
                        FormatValeur.Entier => "0",
                        _ => "#,##0.###",
                    };
                    break;
                case int i:
                    cellule.Value = i;
                    break;
                case DateTime date:
                    cellule.Value = DateTime.SpecifyKind(date, DateTimeKind.Utc).ToLocalTime();
                    cellule.Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
                    break;
                default:
                    cellule.Value = valeurs[c]!.ToString();
                    break;
            }
        }
    }

    private static string NomFeuille(string titre)
    {
        var propre = new string(titre.Where(c => !"[]:*?/\\".Contains(c)).ToArray());
        return propre.Length > 31 ? propre[..31] : propre.Length == 0 ? "Rapport" : propre;
    }

    /// <summary>Une valeur de rapport écrite pour l'écran et l'impression : « 12 345,00 », « 12,5 % », « 15/10/2026 ».</summary>
    public static string Texte(object? valeur, FormatValeur format) => valeur switch
    {
        null => "",
        decimal d when format == FormatValeur.Pourcentage => $"{d.ToString("0.0", Fr)} %",
        decimal d when format == FormatValeur.Montant => Impression.FormatImpression.Montant(d),
        decimal d => Impression.FormatImpression.Quantite(d),
        int i => i.ToString(Fr),
        DateTime date => Impression.FormatImpression.Date(date),
        _ => valeur.ToString() ?? "",
    };

    private static readonly System.Globalization.CultureInfo Fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
}
