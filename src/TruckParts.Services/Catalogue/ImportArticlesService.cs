using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;

namespace TruckParts.Services.Catalogue;

/// <summary>Une colonne que l'import sait lire, avec les en-têtes acceptés (comparés sans accents ni espaces).</summary>
public sealed record ColonneImport(string Cle, string EnTete, string Exemple, params string[] Synonymes);

/// <summary>Une ligne du fichier Excel, lue et vérifiée.</summary>
public sealed class LigneImport
{
    public int NumeroLigne { get; init; }
    public string? Code { get; set; }
    public string? Designation { get; set; }
    public string? Famille { get; set; }
    public string? SousFamille { get; set; }
    public string? Marque { get; set; }
    public string? RefOE { get; set; }
    public string? MarqueOE { get; set; }
    public string? AutresRefs { get; set; }
    public string? RefFournisseur { get; set; }
    public string? CodeBarres { get; set; }
    public EtatArticle? Etat { get; set; }
    public string? Unite { get; set; }
    public string? Emplacement { get; set; }
    public decimal? PrixAchat { get; set; }
    public decimal? PrixDetail { get; set; }
    public decimal? PrixGarage { get; set; }
    public decimal? PrixRevendeur { get; set; }
    public decimal? Consigne { get; set; }
    public decimal? Stock { get; set; }
    public decimal? StockMin { get; set; }
    public decimal? StockMax { get; set; }
    public int? Garantie { get; set; }

    /// <summary>Vrai si un article a déjà ce code dans la base.</summary>
    public bool Existe { get; set; }
    public List<string> Erreurs { get; } = [];
    public bool Valide => Erreurs.Count == 0;
    public string Statut => !Valide ? "Erreur" : Existe ? "Existe déjà" : "Nouveau";
    public string ErreursTexte => string.Join(" ; ", Erreurs);
}

public sealed record ApercuImport(
    string Fichier, IReadOnlyList<string> ColonnesReconnues, IReadOnlyList<string> ColonnesIgnorees, IReadOnlyList<LigneImport> Lignes)
{
    public int Valides => Lignes.Count(l => l.Valide);
    public int EnErreur => Lignes.Count(l => !l.Valide);
    public int Nouveaux => Lignes.Count(l => l.Valide && !l.Existe);
    public int Existants => Lignes.Count(l => l.Valide && l.Existe);
    public bool AStock => ColonnesReconnues.Contains("Stock");
}

public sealed record BilanImport(
    int Crees, int MisAJour, int Ignores, int MouvementsStock, int FamillesCreees, int MarquesCreees, int EmplacementsCrees);

/// <summary>
/// Import de la liste d'articles existante depuis un fichier Excel (.xlsx), avec la colonne emplacement.
/// Les familles, marques et emplacements inconnus sont créés. Le stock passe par des mouvements de stock.
/// </summary>
public sealed class ImportArticlesService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    public const int MaximumLignes = 50_000;
    private const int LignesParLot = 500;

    public static IReadOnlyList<ColonneImport> Colonnes { get; } =
    [
        new("Code", "Code", "FR-0001", "CODE", "CODEINTERNE", "CODEARTICLE", "REFINTERNE", "REFERENCEINTERNE"),
        new("Designation", "Désignation", "Filtre à huile", "DESIGNATION", "LIBELLE", "DESCRIPTION", "NOM", "ARTICLE"),
        new("Famille", "Famille", "Filtration", "FAMILLE"),
        new("SousFamille", "Sous-famille", "Filtres à huile", "SOUSFAMILLE"),
        new("Marque", "Marque", "Mann-Filter", "MARQUE", "MARQUEFABRICANT", "FABRICANT", "MARQUEPIECE"),
        new("RefOE", "Réf OE", "7420541379", "REFOE", "REFERENCEOE", "OE", "REFORIGINE", "REFERENCEORIGINE", "REFCONSTRUCTEUR", "NUMEROOE"),
        new("MarqueOE", "Marque OE", "Renault Trucks", "MARQUEOE", "CONSTRUCTEUR", "MARQUECAMION", "MARQUEREFOE"),
        new("AutresRefs", "Autres réfs", "HU 12 140 x; 51.05501-7174", "AUTRESREFS", "AUTRESREFERENCES", "EQUIVALENCES", "EQUIVALENTS", "REFAFTERMARKET", "REFERENCES"),
        new("RefFournisseur", "Réf fournisseur", "F-88213", "REFFOURNISSEUR", "REFERENCEFOURNISSEUR"),
        new("CodeBarres", "Code-barres", "4011558012345", "CODEBARRES", "CODEBARRE", "EAN", "GENCOD"),
        new("Etat", "État", "Neuf", "ETAT"),
        new("Unite", "Unité", "U", "UNITE"),
        new("PrixAchat", "Prix achat", "1500", "PRIXACHAT", "PA", "PRIXDACHAT", "COUTACHAT", "PRIXACHATHT"),
        new("PrixDetail", "Prix détail", "2400", "PRIXDETAIL", "PRIXVENTE", "PV", "PRIX", "PRIXDEVENTE"),
        new("PrixGarage", "Prix garage", "2200", "PRIXGARAGE"),
        new("PrixRevendeur", "Prix revendeur", "2000", "PRIXREVENDEUR", "PRIXGROS", "PRIXGROSSISTE"),
        new("Consigne", "Consigne", "0", "CONSIGNE", "MONTANTCONSIGNE"),
        new("Stock", "Stock", "12", "STOCK", "QTE", "QUANTITE", "QTESTOCK", "STOCKACTUEL"),
        new("StockMin", "Stock min", "4", "STOCKMIN", "MIN", "STOCKMINIMUM"),
        new("StockMax", "Stock max", "20", "STOCKMAX", "MAX", "STOCKMAXIMUM"),
        new("Emplacement", "Emplacement", "A-03-2-05", "EMPLACEMENT", "RAYON", "CASIER", "ADRESSE", "LOCALISATION"),
        new("Garantie", "Garantie (mois)", "6", "GARANTIE", "GARANTIEMOIS"),
    ];

    /// <summary>Crée un fichier Excel vide avec les bons en-têtes et une ligne d'exemple.</summary>
    public static void CreerModele(string chemin)
    {
        using var classeur = new XLWorkbook();
        var feuille = classeur.Worksheets.Add("Articles");
        for (var i = 0; i < Colonnes.Count; i++)
        {
            feuille.Cell(1, i + 1).Value = Colonnes[i].EnTete;
            feuille.Cell(2, i + 1).Value = Colonnes[i].Exemple;
        }
        feuille.Row(1).Style.Font.Bold = true;
        feuille.Row(2).Style.Font.Italic = true;
        feuille.Columns().AdjustToContents();
        classeur.SaveAs(chemin);
    }

    /// <summary>Lit le fichier et vérifie chaque ligne, sans rien enregistrer.</summary>
    public async Task<Resultat<ApercuImport>> AnalyserAsync(string chemin)
    {
        if (!session.Peut(Permissions.ArticlesImporter)) return Resultat<ApercuImport>.Echec("Vous n'avez pas le droit d'importer des articles.");
        if (!File.Exists(chemin)) return Resultat<ApercuImport>.Echec("Fichier introuvable.");
        if (!Path.GetExtension(chemin).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return Resultat<ApercuImport>.Echec("Le fichier doit être au format Excel .xlsx (dans Excel : Fichier › Enregistrer sous › Classeur Excel).");

        List<LigneImport> lignes;
        List<string> reconnues, ignorees;
        try
        {
            // Lecture partagée : le fichier peut rester ouvert dans Excel.
            await using var flux = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var classeur = new XLWorkbook(flux);
            var feuille = classeur.Worksheets.First();
            var lecture = Lire(feuille);
            if (!lecture.Ok) return Resultat<ApercuImport>.Echec(lecture.Erreur!);
            (lignes, reconnues, ignorees) = lecture.Valeur;
        }
        catch (IOException ex)
        {
            return Resultat<ApercuImport>.Echec($"Impossible de lire le fichier : {ex.Message}");
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or ArgumentException)
        {
            return Resultat<ApercuImport>.Echec("Ce fichier n'est pas un classeur Excel valide.");
        }

        await using var db = await fabrique.CreateDbContextAsync();
        var codesExistants = (await db.Articles.Select(a => a.Code).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var ligne in lignes)
        {
            ligne.Existe = ligne.Code is not null && codesExistants.Contains(ligne.Code);
            if (!ligne.Existe && ligne.Designation is null && ligne.Code is not null)
                ligne.Erreurs.Add("Désignation obligatoire pour un nouvel article.");
        }

        return Resultat<ApercuImport>.Succes(new ApercuImport(Path.GetFileName(chemin), reconnues, ignorees, lignes));
    }

    /// <summary>Enregistre les lignes valides. Les articles existants sont mis à jour seulement si demandé.</summary>
    public async Task<Resultat<BilanImport>> ImporterAsync(ApercuImport apercu, bool mettreAJourExistants)
    {
        if (!session.Peut(Permissions.ArticlesImporter)) return Resultat<BilanImport>.Echec("Vous n'avez pas le droit d'importer des articles.");
        var aImporter = apercu.Lignes.Where(l => l.Valide && (mettreAJourExistants || !l.Existe)).ToList();
        if (aImporter.Count == 0) return Resultat<BilanImport>.Echec("Aucune ligne à importer.");
        if (aImporter.Any(l => l.Stock is not null) && !session.Peut(Permissions.StockAjuster))
            return Resultat<BilanImport>.Echec("Le fichier contient une colonne Stock et vous n'avez pas le droit d'ajuster le stock. Retirez la colonne ou demandez à un gérant.");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        int crees = 0, misAJour = 0, mouvements = 0, famillesCreees = 0, marquesCreees = 0, emplacementsCrees = 0;

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var familles = await db.Familles.ToListAsync();
        var marques = (await db.MarquesFabricants.ToListAsync()).ToDictionary(m => m.Nom, StringComparer.CurrentCultureIgnoreCase);
        var idsParCode = (await db.Articles.Select(a => new { a.Code, a.Id }).ToListAsync())
            .ToDictionary(a => a.Code, a => a.Id, StringComparer.OrdinalIgnoreCase);

        Famille? TrouverFamille(string? nom, Famille? parent)
        {
            if (string.IsNullOrWhiteSpace(nom)) return null;
            var n = nom.Trim();
            // Toutes les familles sont chargées dans ce contexte : f.Parent est renseigné pour chacune.
            var famille = familles.FirstOrDefault(f => f.Parent == parent && string.Equals(f.Nom, n, StringComparison.CurrentCultureIgnoreCase));
            if (famille is not null) return famille;
            famille = new Famille { Nom = Tronquer(n, 80), Parent = parent };
            db.Familles.Add(famille);
            familles.Add(famille);
            famillesCreees++;
            return famille;
        }

        var traitees = 0;
        foreach (var ligne in aImporter)
        {
            Article article;
            var estNouveau = ligne.Code is null || !idsParCode.ContainsKey(ligne.Code);
            if (estNouveau)
            {
                article = new Article
                {
                    Code = ligne.Code ?? await ArticleService.ProchainCodeAutomatiqueAsync(db),
                    CreeLeUtc = maintenant,
                    Etat = EtatArticle.Neuf,
                    Unite = "U",
                };
                db.Articles.Add(article);
            }
            else
            {
                var id = idsParCode[ligne.Code!];
                article = await db.Articles.Include(a => a.References).Include(a => a.Emplacements).AsSplitQuery().SingleAsync(a => a.Id == id);
            }

            if (ligne.Designation is not null) article.Designation = Tronquer(ligne.Designation, 200);
            article.CodeNormalise = Normalisation.Reference(article.Code);
            article.DesignationRecherche = Normalisation.Texte(article.Designation);
            article.ModifieLeUtc = maintenant;

            if (ligne.Famille is not null)
            {
                var famille = TrouverFamille(ligne.Famille, null);
                article.Famille = ligne.SousFamille is null ? famille : TrouverFamille(ligne.SousFamille, famille);
            }
            if (!string.IsNullOrWhiteSpace(ligne.Marque))
            {
                if (!marques.TryGetValue(ligne.Marque.Trim(), out var marque))
                {
                    marque = new MarqueFabricant { Nom = Tronquer(ligne.Marque.Trim(), 80) };
                    db.MarquesFabricants.Add(marque);
                    marques[marque.Nom] = marque;
                    marquesCreees++;
                }
                article.MarqueFabricant = marque;
            }

            if (ligne.Etat is { } etat) article.Etat = etat;
            if (ligne.Unite is not null) article.Unite = Tronquer(ligne.Unite, 10);
            if (ligne.CodeBarres is not null) article.CodeBarres = ArticleService.NormaliserCodeBarres(ligne.CodeBarres);
            if (ligne.Garantie is { } garantie) article.GarantieMois = garantie;
            if (ligne.PrixAchat is { } prixAchat)
            {
                article.PrixAchatDernier = prixAchat;
                if (article.Pmp == 0 && article.StockQte <= 0) article.Pmp = prixAchat;
            }
            if (ligne.PrixDetail is { } pd) article.PrixDetail = pd;
            if (ligne.PrixGarage is { } pg) article.PrixGarage = pg;
            if (ligne.PrixRevendeur is { } pr) article.PrixRevendeur = pr;
            if (ligne.Consigne is { } consigne)
            {
                article.MontantConsigne = consigne;
                if (consigne > 0) article.Etat = EtatArticle.EchangeStandard;
            }
            if (ligne.StockMin is { } min) article.StockMin = min;
            if (ligne.StockMax is { } max) article.StockMax = max;

            // Références : on ajoute celles qui manquent, on ne supprime rien.
            void AjouterReference(TypeReference type, string? marque, string? numero)
            {
                var normalise = Normalisation.Reference(numero);
                if (normalise.Length == 0 || article.References.Any(r => r.Type == type && r.NumeroNormalise == normalise)) return;
                article.References.Add(new ArticleReference
                {
                    Type = type, Marque = Tronquer(marque?.Trim() ?? "", 80), Numero = Tronquer(numero!.Trim(), 60), NumeroNormalise = Tronquer(normalise, 60),
                });
            }
            AjouterReference(TypeReference.OE, ligne.MarqueOE, ligne.RefOE);
            foreach (var autre in Decouper(ligne.AutresRefs)) AjouterReference(TypeReference.Aftermarket, null, autre);
            AjouterReference(TypeReference.Fournisseur, null, ligne.RefFournisseur);

            // Emplacement principal (mode simple) : créé s'il n'existe pas encore.
            if (ligne.Emplacement is not null)
            {
                var emplacement = await EmplacementService.TrouverAsync(db, ligne.Emplacement, creerSiAbsent: true);
                if (emplacement is not null)
                {
                    if (emplacement.Id == 0)
                    {
                        // Nouvel emplacement : enregistré tout de suite pour avoir son identifiant.
                        await db.SaveChangesAsync();
                        emplacementsCrees++;
                    }
                    var actuel = article.Emplacements.FirstOrDefault(e => e.Principal);
                    if (actuel?.EmplacementId != emplacement.Id)
                    {
                        if (actuel is not null) article.Emplacements.Remove(actuel);
                        article.Emplacements.RemoveAll(e => e.EmplacementId == emplacement.Id);
                        article.Emplacements.Add(new ArticleEmplacement { EmplacementId = emplacement.Id, Principal = true });
                    }
                }
            }

            if (ligne.Stock is { } stock && stock != article.StockQte)
            {
                StockService.Appliquer(db, article, stock - article.StockQte,
                    estNouveau ? TypeMouvement.StockInitial : TypeMouvement.Ajustement,
                    estNouveau ? article.PrixAchatDernier : 0,
                    $"Import Excel ({apercu.Fichier}, ligne {ligne.NumeroLigne})", null, session, maintenant);
                mouvements++;
            }

            if (estNouveau) crees++;
            else misAJour++;

            if (++traitees % LignesParLot == 0) await db.SaveChangesAsync();
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        var bilan = new BilanImport(crees, misAJour, apercu.Lignes.Count - aImporter.Count, mouvements, famillesCreees, marquesCreees, emplacementsCrees);
        await audit.EnregistrerAsync(AuditActions.ArticlesImportes, "Article", null,
            $"{apercu.Fichier} : {crees} créé(s), {misAJour} mis à jour, {mouvements} mouvement(s) de stock, {bilan.Ignores} ignoré(s)");
        return Resultat<BilanImport>.Succes(bilan);
    }

    // ---------- Lecture du fichier ----------

    private static Resultat<(List<LigneImport>, List<string>, List<string>)> Lire(IXLWorksheet feuille)
    {
        var derniereLigne = feuille.LastRowUsed()?.RowNumber() ?? 0;
        var derniereColonne = feuille.LastColumnUsed()?.ColumnNumber() ?? 0;
        if (derniereLigne == 0) return Resultat<(List<LigneImport>, List<string>, List<string>)>.Echec("La première feuille du fichier est vide.");

        // La ligne d'en-têtes est la première (parmi les 10 premières) qui contient « Désignation » ou « Code ».
        Dictionary<int, ColonneImport>? colonnes = null;
        var ligneEnTetes = 0;
        var ignorees = new List<string>();
        for (var r = 1; r <= Math.Min(10, derniereLigne) && colonnes is null; r++)
        {
            var trouvees = new Dictionary<int, ColonneImport>();
            var autres = new List<string>();
            for (var c = 1; c <= derniereColonne; c++)
            {
                var texte = Texte(feuille.Cell(r, c).Value);
                if (texte is null) continue;
                var cle = Normalisation.Cle(texte);
                var colonne = Colonnes.FirstOrDefault(col => col.Synonymes.Contains(cle));
                if (colonne is not null && trouvees.Values.All(v => v.Cle != colonne.Cle)) trouvees[c] = colonne;
                else autres.Add(texte);
            }
            if (trouvees.Values.Any(v => v.Cle is "Designation" or "Code"))
            {
                colonnes = trouvees;
                ligneEnTetes = r;
                ignorees = autres;
            }
        }
        if (colonnes is null)
            return Resultat<(List<LigneImport>, List<string>, List<string>)>.Echec(
                "Aucune ligne d'en-têtes trouvée : la première ligne doit contenir au moins « Code » ou « Désignation ». Utilisez le modèle Excel proposé.");
        if (derniereLigne - ligneEnTetes > MaximumLignes)
            return Resultat<(List<LigneImport>, List<string>, List<string>)>.Echec($"Le fichier dépasse {MaximumLignes} lignes : découpez-le en plusieurs fichiers.");

        var lignes = new List<LigneImport>();
        var codesVus = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var r = ligneEnTetes + 1; r <= derniereLigne; r++)
        {
            var valeurs = colonnes.ToDictionary(kv => kv.Value.Cle, kv => feuille.Cell(r, kv.Key).Value);
            if (valeurs.Values.All(v => Texte(v) is null)) continue;
            var ligne = Analyser(r, valeurs);
            if (ligne.Code is not null)
            {
                if (codesVus.TryGetValue(ligne.Code, out var premiere)) ligne.Erreurs.Add($"Code déjà présent à la ligne {premiere}.");
                else codesVus[ligne.Code] = r;
            }
            lignes.Add(ligne);
        }
        return Resultat<(List<LigneImport>, List<string>, List<string>)>.Succes(
            (lignes, colonnes.Values.Select(c => c.Cle).ToList(), ignorees));
    }

    private static LigneImport Analyser(int numero, Dictionary<string, XLCellValue> v)
    {
        var l = new LigneImport { NumeroLigne = numero };
        string? T(string cle) => v.TryGetValue(cle, out var x) ? Texte(x) : null;
        decimal? D(string cle, string nom)
        {
            if (!v.TryGetValue(cle, out var x) || Texte(x) is null) return null;
            var d = Nombre(x);
            if (d is null) l.Erreurs.Add($"{nom} : « {Texte(x)} » n'est pas un nombre.");
            else if (d < 0) l.Erreurs.Add($"{nom} ne peut pas être négatif.");
            return d;
        }

        var code = T("Code");
        l.Code = code is null ? null : ArticleService.NormaliserCode(code);
        if (l.Code?.Length > 40) l.Erreurs.Add("Code trop long (40 caractères au plus).");
        l.Designation = T("Designation");
        if (l.Designation is null && l.Code is null) l.Erreurs.Add("Ni code ni désignation.");
        l.Famille = T("Famille");
        l.SousFamille = T("SousFamille");
        if (l.SousFamille is not null && l.Famille is null) l.Erreurs.Add("Sous-famille sans famille.");
        l.Marque = T("Marque");
        l.RefOE = T("RefOE");
        l.MarqueOE = T("MarqueOE");
        l.AutresRefs = T("AutresRefs");
        l.RefFournisseur = T("RefFournisseur");
        l.CodeBarres = T("CodeBarres");
        l.Unite = T("Unite");
        l.Emplacement = T("Emplacement");
        if (l.Emplacement is not null && CodesEmplacement.Normaliser(l.Emplacement).Length > 30) l.Erreurs.Add("Emplacement trop long.");

        if (T("Etat") is { } etat)
        {
            l.Etat = Libelles.LireEtat(etat);
            if (l.Etat is null) l.Erreurs.Add($"État « {etat} » inconnu (Neuf, Échange standard ou Occasion).");
        }
        l.PrixAchat = D("PrixAchat", "Prix achat");
        l.PrixDetail = D("PrixDetail", "Prix détail");
        l.PrixGarage = D("PrixGarage", "Prix garage");
        l.PrixRevendeur = D("PrixRevendeur", "Prix revendeur");
        l.Consigne = D("Consigne", "Consigne");
        l.Stock = D("Stock", "Stock");
        l.StockMin = D("StockMin", "Stock min");
        l.StockMax = D("StockMax", "Stock max");
        if (l.StockMin is { } min && l.StockMax is { } max && max > 0 && min > max) l.Erreurs.Add("Stock min plus grand que stock max.");
        if (D("Garantie", "Garantie") is { } garantie)
        {
            if (garantie > 120 || garantie != Math.Floor(garantie)) l.Erreurs.Add("Garantie : nombre de mois entier, de 0 à 120.");
            else l.Garantie = (int)garantie;
        }
        return l;
    }

    /// <summary>Texte d'une cellule (les nombres entiers gardent tous leurs chiffres : 7420541379).</summary>
    private static string? Texte(XLCellValue valeur)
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

    private static decimal? Nombre(XLCellValue valeur) =>
        valeur.Type == XLDataType.Number ? Math.Round((decimal)valeur.GetNumber(), 3) : LireNombre(Texte(valeur));

    /// <summary>Lit « 1 250,50 », « 1250.50 », « 1.250,50 », « 2 400 DA ».</summary>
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

    private static IEnumerable<string> Decouper(string? liste) =>
        (liste ?? "").Split([';', '|', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Tronquer(string texte, int longueur) => texte.Length <= longueur ? texte : texte[..longueur];
}
