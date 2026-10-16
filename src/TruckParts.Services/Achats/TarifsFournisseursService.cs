using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Excel;
using TruckParts.Services.Securite;
using TruckParts.Services.Ventes;

namespace TruckParts.Services.Achats;

public enum Correspondance
{
    /// <summary>Déjà lié à cet article chez ce fournisseur (même référence fournisseur).</summary>
    Liee,

    /// <summary>Un de nos articles a ce code ou cette référence : le lien sera créé.</summary>
    ParReference,

    /// <summary>Un seul de nos articles a ce numéro OE : le lien sera créé.</summary>
    ParOE,

    /// <summary>Plusieurs de nos articles ont ce numéro OE : à choisir sur la fiche.</summary>
    Ambigue,

    /// <summary>Pas encore dans notre catalogue.</summary>
    Nouvelle,
}

/// <summary>Une ligne du fichier du fournisseur, lue, vérifiée et rapprochée de notre catalogue.</summary>
public sealed class LigneTarifImport
{
    public int NumeroLigne { get; init; }
    public string Reference { get; set; } = "";
    public string? Designation { get; set; }
    public string? Marque { get; set; }
    public List<string> ReferencesOE { get; } = [];
    public decimal Prix { get; set; }
    public decimal? Conditionnement { get; set; }
    public string? Disponibilite { get; set; }
    public List<string> Erreurs { get; } = [];
    public bool Valide => Erreurs.Count == 0;

    public Correspondance Correspondance { get; set; } = Correspondance.Nouvelle;
    public int? ArticleId { get; set; }
    public string? ArticleCode { get; set; }
    public decimal? AncienPrix { get; set; }
    public decimal? PrixDetail { get; set; }

    /// <summary>Nouvelle ligne : à créer comme article (case cochée dans l'aperçu).</summary>
    public bool Creer { get; set; }

    public decimal? Evolution => AncienPrix is > 0 ? Math.Round((Prix - AncienPrix.Value) / AncienPrix.Value * 100, 1) : null;

    public string Statut => !Valide ? "Erreur" : Correspondance switch
    {
        Correspondance.Liee => "Déjà lié",
        Correspondance.ParReference => "Trouvé (référence)",
        Correspondance.ParOE => "Trouvé (OE)",
        Correspondance.Ambigue => "Plusieurs articles",
        _ => "Nouveau",
    };

    public string ErreursTexte => string.Join(" ; ", Erreurs);
    public string ReferencesOETexte => string.Join(", ", ReferencesOE);
}

public sealed record ApercuTarif(
    int FournisseurId, string FournisseurNom, string Fichier, string Devise, decimal TauxChange,
    IReadOnlyList<string> ColonnesReconnues, IReadOnlyList<string> ColonnesIgnorees, IReadOnlyList<LigneTarifImport> Lignes)
{
    public int Valides => Lignes.Count(l => l.Valide);
    public int EnErreur => Lignes.Count(l => !l.Valide);
    public int Rapprochees => Lignes.Count(l => l.Valide && l.ArticleId is not null);
    public int Nouvelles => Lignes.Count(l => l.Valide && l.Correspondance == Correspondance.Nouvelle);
    public int Hausses => Lignes.Count(l => l.Valide && l.Evolution > 0);
}

/// <param name="MettreAJourPrix">Le prix du fichier devient le dernier prix du fournisseur pour nos articles liés.</param>
/// <param name="CreerLiens">Les articles trouvés par référence ou par OE sont liés à ce fournisseur (avec sa référence).</param>
/// <param name="CoefficientDetail">Nouveaux articles : prix détail = prix en DA × coefficient (0 = pas de prix, à remplir).</param>
public sealed record OptionsTarif(bool MettreAJourPrix = true, bool CreerLiens = true, decimal CoefficientDetail = 0);

public sealed record BilanTarif(int Lignes, int PrixMisAJour, int LiensCrees, int ArticlesCrees);

/// <summary>Une offre d'un fournisseur pour une pièce (comparaison des fournisseurs).</summary>
public sealed record OffreFournisseur(
    int FournisseurId, string FournisseurNom, string Reference, string Designation, string? Marque, string? ReferencesOE,
    decimal Prix, string Devise, decimal PrixDA, string? Disponibilite, DateTime DateTarifUtc, int? ArticleId, string? ArticleCode, decimal? Stock);

/// <summary>Article dont le nouveau coût fournisseur mange la marge (après un import).</summary>
public sealed record AlerteMarge(int ArticleId, string Code, string Designation, decimal CoutDA, decimal PrixDetail, decimal MargePct);

public sealed record TarifResume(int FournisseurId, string FournisseurNom, string Fichier, DateTime DateUtc, string Devise, decimal TauxChange, int Lignes, int Rapprochees);

/// <summary>
/// Catalogues des fournisseurs (option après l'étape 7) : import de leur liste de prix Excel, rapprochement avec nos
/// articles (référence du fournisseur, notre code ou une référence, numéro OE), mise à jour des derniers prix, création
/// des articles qui manquent, et comparaison des offres de tous les fournisseurs pour une pièce.
/// </summary>
public sealed class TarifsFournisseursService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    public const int MaximumLignes = 100_000;
    private const string Refus = "Il faut les droits « achats » et « voir les prix d'achat » pour importer un catalogue fournisseur.";

    public static IReadOnlyList<ColonneImport> Colonnes { get; } =
    [
        new("Reference", "Référence", "F-88213", "REFERENCE", "REF", "REFFOURNISSEUR", "REFERENCEFOURNISSEUR", "CODE", "CODEARTICLE", "ARTICLE", "NUMERO", "REFART"),
        new("Designation", "Désignation", "Filtre à huile Renault DXi11", "DESIGNATION", "LIBELLE", "DESCRIPTION", "NOM", "PRODUIT"),
        new("Marque", "Marque", "Mann-Filter", "MARQUE", "FABRICANT", "MARQUEPIECE", "BRAND"),
        new("RefOE", "Réf OE", "7420541379; 5001866352", "REFOE", "REFERENCEOE", "OE", "REFORIGINE", "REFERENCEORIGINE", "REFCONSTRUCTEUR", "NUMEROOE", "ORIGINE"),
        new("Prix", "Prix", "1450", "PRIX", "PRIXNET", "PU", "PRIXUNITAIRE", "TARIF", "PRIXHT", "PRIXNETHT", "PRIXACHAT", "PRICE"),
        new("Remise", "Remise %", "0", "REMISE", "REMISEPOURCENT", "REMISEPCT", "DISCOUNT"),
        new("Conditionnement", "Conditionnement", "1", "CONDITIONNEMENT", "COLISAGE", "QTEPARCOLIS", "UNITEVENTE", "PAR"),
        new("Disponibilite", "Disponibilité", "En stock", "DISPONIBILITE", "DISPO", "STOCK", "QTEDISPO", "DELAI"),
    ];

    public static void CreerModele(string chemin) => LecteurExcel.CreerModele(chemin, "Catalogue", Colonnes);

    private bool PeutImporter => session.Peut(Permissions.AchatsGerer) && session.Peut(Permissions.PrixAchatVoir);

    /// <summary>Lit le fichier, vérifie chaque ligne et la rapproche de notre catalogue, sans rien enregistrer.</summary>
    /// <param name="tauxChange">DA pour une unité de la devise du fournisseur (1 pour un fournisseur en DA).</param>
    public async Task<Resultat<ApercuTarif>> AnalyserAsync(int fournisseurId, string chemin, decimal tauxChange = 1)
    {
        if (!PeutImporter) return Resultat<ApercuTarif>.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var fournisseur = await db.Fournisseurs.AsNoTracking().SingleOrDefaultAsync(f => f.Id == fournisseurId && f.Actif);
        if (fournisseur is null) return Resultat<ApercuTarif>.Echec("Choisissez le fournisseur du catalogue.");
        if (fournisseur.Devise == "DA") tauxChange = 1;
        if (tauxChange <= 0) return Resultat<ApercuTarif>.Echec($"Indiquez le taux de change ({fournisseur.Devise} en DA) pour comparer les prix.");

        var lecture = LecteurExcel.Lire(chemin, Colonnes, ["Reference"], MaximumLignes);
        if (!lecture.Ok) return Resultat<ApercuTarif>.Echec(lecture.Erreur!);
        var feuille = lecture.Valeur!;
        if (!feuille.ColonnesReconnues.Contains("Prix"))
            return Resultat<ApercuTarif>.Echec("Le fichier n'a pas de colonne de prix (« Prix », « Prix net », « PU », « Tarif »…).");

        var lignes = new List<LigneTarifImport>();
        var vues = new Dictionary<string, int>();
        foreach (var l in feuille.Lignes)
        {
            var ligne = new LigneTarifImport { NumeroLigne = l.Numero };
            ligne.Reference = Tronquer(l.Texte("Reference"), 60) ?? "";
            ligne.Designation = Tronquer(l.Texte("Designation"), 200);
            ligne.Marque = Tronquer(l.Texte("Marque"), 80);
            foreach (var oe in (l.Texte("RefOE") ?? "").Split([';', ',', '/', '|', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (Normalisation.Reference(oe).Length >= 3 && ligne.ReferencesOE.Count < 10) ligne.ReferencesOE.Add(oe);
            var prix = Nombre(l, "Prix");
            var remise = Nombre(l, "Remise") ?? 0;
            ligne.Conditionnement = Nombre(l, "Conditionnement");
            ligne.Disponibilite = Tronquer(l.Texte("Disponibilite"), 40);

            if (ligne.Reference.Length == 0) ligne.Erreurs.Add("Référence manquante.");
            else if (vues.TryGetValue(Normalisation.Reference(ligne.Reference), out var premiere)) ligne.Erreurs.Add($"Référence déjà à la ligne {premiere}.");
            else vues[Normalisation.Reference(ligne.Reference)] = ligne.NumeroLigne;
            if (prix is null || prix < 0) ligne.Erreurs.Add("Prix manquant ou illisible.");
            if (remise is < 0 or >= 100) ligne.Erreurs.Add("Remise entre 0 et 99 %.");
            ligne.Prix = Math.Round((prix ?? 0) * (1 - remise / 100m), 2, MidpointRounding.AwayFromZero);
            lignes.Add(ligne);
        }

        await RapprocherAsync(db, fournisseurId, lignes.Where(x => x.Valide).ToList());
        return Resultat<ApercuTarif>.Succes(new ApercuTarif(fournisseurId, fournisseur.Nom, Path.GetFileName(chemin), fournisseur.Devise, tauxChange,
            feuille.ColonnesReconnues, feuille.ColonnesIgnorees, lignes));
    }

    /// <summary>Retrouve notre article pour chaque ligne : lien fournisseur, puis notre code ou une référence, puis le numéro OE.</summary>
    private static async Task RapprocherAsync(TruckPartsDbContext db, int fournisseurId, List<LigneTarifImport> lignes)
    {
        var liens = await db.ArticleFournisseurs.AsNoTracking().Where(af => af.FournisseurId == fournisseurId)
            .Select(af => new { af.ArticleId, af.ReferenceNormalisee, af.DernierPrix }).ToListAsync();
        var parLien = liens.Where(x => x.ReferenceNormalisee.Length > 0).GroupBy(x => x.ReferenceNormalisee).ToDictionary(g => g.Key, g => g.First());
        var prixParArticle = liens.ToDictionary(x => x.ArticleId, x => x.DernierPrix);
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif).Select(a => new { a.Id, a.Code, a.CodeNormalise, a.PrixDetail }).ToListAsync();
        var parId = articles.ToDictionary(a => a.Id);
        var parCode = articles.GroupBy(a => a.CodeNormalise).ToDictionary(g => g.Key, g => g.Select(a => a.Id).ToList());
        var references = await db.ArticleReferences.AsNoTracking().Select(r => new { r.ArticleId, r.Type, r.NumeroNormalise }).ToListAsync();
        var parReference = references.Where(r => parId.ContainsKey(r.ArticleId)).GroupBy(r => r.NumeroNormalise)
            .ToDictionary(g => g.Key, g => g.Select(r => r.ArticleId).Distinct().ToList());
        var parOE = references.Where(r => r.Type == TypeReference.OE && parId.ContainsKey(r.ArticleId)).GroupBy(r => r.NumeroNormalise)
            .ToDictionary(g => g.Key, g => g.Select(r => r.ArticleId).Distinct().ToList());

        foreach (var l in lignes)
        {
            var cle = Normalisation.Reference(l.Reference);
            if (parLien.TryGetValue(cle, out var lien) && parId.ContainsKey(lien.ArticleId))
            {
                l.Correspondance = Correspondance.Liee;
                l.ArticleId = lien.ArticleId;
            }
            else if ((parCode.GetValueOrDefault(cle) ?? parReference.GetValueOrDefault(cle)) is [var unique])
            {
                l.Correspondance = Correspondance.ParReference;
                l.ArticleId = unique;
            }
            else
            {
                var candidats = l.ReferencesOE.SelectMany(oe => parOE.GetValueOrDefault(Normalisation.Reference(oe)) ?? []).Distinct().ToList();
                if (candidats is [var seul])
                {
                    l.Correspondance = Correspondance.ParOE;
                    l.ArticleId = seul;
                }
                else if (candidats.Count > 1) l.Correspondance = Correspondance.Ambigue;
            }
            if (l.ArticleId is { } id)
            {
                l.ArticleCode = parId[id].Code;
                l.PrixDetail = parId[id].PrixDetail;
                l.AncienPrix = prixParArticle.TryGetValue(id, out var p) && p > 0 ? p : null;
            }
        }
    }

    /// <summary>
    /// Enregistre le catalogue (il remplace le précédent de ce fournisseur), met à jour les derniers prix et les liens,
    /// et crée les nouveaux articles cochés. Les prix de revient et le PMP ne changent qu'avec une vraie réception.
    /// </summary>
    public async Task<Resultat<BilanTarif>> AppliquerAsync(ApercuTarif apercu, OptionsTarif options)
    {
        if (!PeutImporter) return Resultat<BilanTarif>.Echec(Refus);
        var valides = apercu.Lignes.Where(l => l.Valide).ToList();
        if (valides.Count == 0) return Resultat<BilanTarif>.Echec("Aucune ligne valide dans le fichier.");
        var aCreer = valides.Where(l => l.Creer && l.Correspondance == Correspondance.Nouvelle).ToList();
        if (aCreer.Count > 0 && !session.Peut(Permissions.ArticlesGerer)) return Resultat<BilanTarif>.Echec("Vous n'avez pas le droit de créer des articles.");
        if (aCreer.Any(l => string.IsNullOrWhiteSpace(l.Designation)))
            return Resultat<BilanTarif>.Echec("Une ligne à créer n'a pas de désignation : ajoutez-la dans le fichier ou décochez-la.");
        if (options.CoefficientDetail is < 0 or > 10) return Resultat<BilanTarif>.Echec("Le coefficient de prix détail est entre 0 et 10 (ex. 1,35).");

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var fournisseur = await db.Fournisseurs.SingleOrDefaultAsync(f => f.Id == apercu.FournisseurId && f.Actif);
        if (fournisseur is null) return Resultat<BilanTarif>.Echec("Fournisseur introuvable.");
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        int prixMisAJour = 0, liensCrees = 0, articlesCrees = 0;

        // Nouveaux articles cochés : notre code automatique, la référence du fournisseur et les OE en références.
        var marques = (await db.MarquesFabricants.ToListAsync()).ToDictionary(m => m.Nom, StringComparer.CurrentCultureIgnoreCase);
        foreach (var l in aCreer)
        {
            MarqueFabricant? marque = null;
            if (l.Marque is { } nom && !marques.TryGetValue(nom, out marque))
            {
                marque = new MarqueFabricant { Nom = nom };
                db.MarquesFabricants.Add(marque);
                marques[nom] = marque;
            }
            var prixDA = Math.Round(l.Prix * apercu.TauxChange, 2, MidpointRounding.AwayFromZero);
            var article = new Article
            {
                Code = await ArticleService.ProchainCodeAutomatiqueAsync(db), Designation = l.Designation!, MarqueFabricant = marque,
                PrixAchatDernier = apercu.Devise == "DA" ? l.Prix : prixDA,
                PrixDetail = options.CoefficientDetail > 0 ? Math.Round(prixDA * options.CoefficientDetail, 0, MidpointRounding.AwayFromZero) : 0,
                Etat = EtatArticle.Neuf, Unite = "U", CreeLeUtc = maintenant, ModifieLeUtc = maintenant,
                Notes = $"Créé depuis le catalogue {fournisseur.Nom} ({apercu.Fichier}).",
            };
            article.CodeNormalise = Normalisation.Reference(article.Code);
            article.DesignationRecherche = Normalisation.Texte(article.Designation);
            article.References.Add(new ArticleReference { Type = TypeReference.Aftermarket, Marque = l.Marque ?? "", Numero = l.Reference, NumeroNormalise = Normalisation.Reference(l.Reference) });
            foreach (var oe in l.ReferencesOE.DistinctBy(Normalisation.Reference))
                article.References.Add(new ArticleReference { Type = TypeReference.OE, Numero = oe, NumeroNormalise = Normalisation.Reference(oe) });
            db.Articles.Add(article);
            await db.SaveChangesAsync(); // il faut son identifiant pour le lien et la ligne du catalogue
            l.ArticleId = article.Id;
            l.ArticleCode = article.Code;
            l.Correspondance = Correspondance.ParReference;
            articlesCrees++;
        }

        // Liens fournisseur et derniers prix.
        var liens = await db.ArticleFournisseurs.Where(af => af.FournisseurId == fournisseur.Id).ToDictionaryAsync(af => af.ArticleId);
        var dejaPrefere = (await db.ArticleFournisseurs.Where(af => af.Prefere).Select(af => af.ArticleId).ToListAsync()).ToHashSet();
        foreach (var l in valides.Where(l => l.ArticleId is not null).DistinctBy(l => l.ArticleId))
        {
            var id = l.ArticleId!.Value;
            if (!liens.TryGetValue(id, out var lien))
            {
                if (!options.CreerLiens && l.Correspondance != Correspondance.Liee && !aCreer.Contains(l)) continue;
                lien = new ArticleFournisseur { ArticleId = id, FournisseurId = fournisseur.Id, Prefere = !dejaPrefere.Contains(id) };
                db.ArticleFournisseurs.Add(lien);
                liens[id] = lien;
                liensCrees++;
            }
            lien.ReferenceFournisseur = l.Reference;
            lien.ReferenceNormalisee = Normalisation.Reference(l.Reference);
            if (options.MettreAJourPrix && lien.DernierPrix != l.Prix)
            {
                lien.DernierPrix = l.Prix;
                prixMisAJour++;
            }
        }

        // Le catalogue lui-même (remplace le précédent).
        var ancien = await db.TarifsFournisseurs.SingleOrDefaultAsync(t => t.FournisseurId == fournisseur.Id);
        if (ancien is not null)
        {
            await db.LignesTarifsFournisseurs.Where(x => x.TarifId == ancien.Id).ExecuteDeleteAsync();
            db.TarifsFournisseurs.Remove(ancien);
            await db.SaveChangesAsync();
        }
        var tarif = new TarifFournisseur
        {
            FournisseurId = fournisseur.Id, NomFichier = Tronquer(apercu.Fichier, 200)!, DateUtc = maintenant, Devise = apercu.Devise,
            TauxChange = apercu.TauxChange, NombreLignes = valides.Count, NomUtilisateur = session.NomUtilisateur,
        };
        db.TarifsFournisseurs.Add(tarif);
        await db.SaveChangesAsync();
        foreach (var lot in valides.Chunk(1_000))
        {
            foreach (var l in lot)
                db.LignesTarifsFournisseurs.Add(new LigneTarifFournisseur
                {
                    TarifId = tarif.Id, Reference = l.Reference, ReferenceNormalisee = Normalisation.Reference(l.Reference),
                    Designation = l.Designation ?? "", DesignationRecherche = Normalisation.Texte(l.Designation), Marque = l.Marque,
                    ReferencesOE = Tronquer(string.Join("; ", l.ReferencesOE), 300),
                    ReferencesOENormalisees = Tronquer(l.ReferencesOE.Count == 0 ? "" : "|" + string.Join("|", l.ReferencesOE.Select(Normalisation.Reference)) + "|", 320) ?? "",
                    Prix = l.Prix, PrixDA = Math.Round(l.Prix * apercu.TauxChange, 2, MidpointRounding.AwayFromZero),
                    Conditionnement = l.Conditionnement, Disponibilite = l.Disponibilite, ArticleId = l.ArticleId,
                });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.CatalogueFournisseur, "Fournisseur", fournisseur.Id.ToString(),
            $"{apercu.Fichier} : {valides.Count} lignes, {prixMisAJour} prix mis à jour, {liensCrees} liens créés, {articlesCrees} articles créés");
        return Resultat<BilanTarif>.Succes(new BilanTarif(valides.Count, prixMisAJour, liensCrees, articlesCrees));
    }

    public async Task<IReadOnlyList<TarifResume>> ListerAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var tarifs = await db.TarifsFournisseurs.AsNoTracking()
            .Select(t => new { t.FournisseurId, t.Fournisseur.Nom, t.NomFichier, t.DateUtc, t.Devise, t.TauxChange, t.NombreLignes, Rapprochees = t.Lignes.Count(l => l.ArticleId != null) })
            .ToListAsync();
        return tarifs.OrderBy(t => t.Nom).Select(t => new TarifResume(t.FournisseurId, t.Nom, t.NomFichier, t.DateUtc, t.Devise, t.TauxChange, t.NombreLignes, t.Rapprochees)).ToList();
    }

    /// <summary>
    /// Toutes les offres des fournisseurs pour une pièce : par référence (du fournisseur ou une des nôtres), numéro OE,
    /// code article ou mots de la désignation ; de la moins chère à la plus chère en DA. Sans le droit de voir les prix
    /// d'achat, les prix sont à zéro.
    /// </summary>
    public async Task<IReadOnlyList<OffreFournisseur>> OffresAsync(string texte, int maximum = 200)
    {
        if (string.IsNullOrWhiteSpace(texte)) return [];
        await using var db = await fabrique.CreateDbContextAsync();
        var reference = Normalisation.Reference(texte);
        var mots = Normalisation.Texte(texte).Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // Nos articles qui répondent (code ou référence) : leurs OE servent aussi à trouver les offres équivalentes.
        var articlesTrouves = reference.Length >= 3
            ? await db.Articles.AsNoTracking().Where(a => a.CodeNormalise == reference || a.References.Any(r => r.NumeroNormalise == reference)).Select(a => a.Id).ToListAsync()
            : [];
        var oe = articlesTrouves.Count == 0 ? [] : await db.ArticleReferences.AsNoTracking()
            .Where(r => articlesTrouves.Contains(r.ArticleId) && r.Type == TypeReference.OE).Select(r => r.NumeroNormalise).Distinct().ToListAsync();
        var motifs = oe.Append(reference).Where(x => x.Length >= 3).Select(x => $"|{x}|").Distinct().ToList();

        var requete = db.LignesTarifsFournisseurs.AsNoTracking();
        IQueryable<LigneTarifFournisseur> filtre;
        if (reference.Length >= 3)
            filtre = requete.Where(l => l.ReferenceNormalisee == reference || (l.ArticleId != null && articlesTrouves.Contains(l.ArticleId.Value))
                || motifs.Any(m => l.ReferencesOENormalisees.Contains(m)));
        else filtre = requete.Where(_ => false);
        var lignes = await filtre.Take(maximum).ToListAsync();
        if (lignes.Count == 0 && mots.Length > 0)
        {
            var parMots = requete;
            foreach (var mot in mots) parMots = parMots.Where(l => l.DesignationRecherche.Contains(mot));
            lignes = await parMots.Take(maximum).ToListAsync();
        }
        return await OffresDepuisAsync(db, lignes);
    }

    /// <summary>Les offres des fournisseurs pour un de nos articles (lignes rapprochées et mêmes numéros OE).</summary>
    public async Task<IReadOnlyList<OffreFournisseur>> OffresArticleAsync(int articleId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var motifs = (await db.ArticleReferences.AsNoTracking().Where(r => r.ArticleId == articleId && r.Type == TypeReference.OE)
            .Select(r => r.NumeroNormalise).ToListAsync()).Where(x => x.Length >= 3).Select(x => $"|{x}|").ToList();
        var lignes = await db.LignesTarifsFournisseurs.AsNoTracking()
            .Where(l => l.ArticleId == articleId || motifs.Any(m => l.ReferencesOENormalisees.Contains(m))).Take(200).ToListAsync();
        return await OffresDepuisAsync(db, lignes);
    }

    private async Task<IReadOnlyList<OffreFournisseur>> OffresDepuisAsync(TruckPartsDbContext db, List<LigneTarifFournisseur> lignes)
    {
        if (lignes.Count == 0) return [];
        var voirPrix = session.Peut(Permissions.PrixAchatVoir);
        var idsTarifs = lignes.Select(l => l.TarifId).Distinct().ToList();
        var tarifs = await db.TarifsFournisseurs.AsNoTracking().Where(t => idsTarifs.Contains(t.Id))
            .Select(t => new { t.Id, t.FournisseurId, t.Fournisseur.Nom, t.Devise, t.DateUtc }).ToDictionaryAsync(t => t.Id);
        var idsArticles = lignes.Where(l => l.ArticleId != null).Select(l => l.ArticleId!.Value).Distinct().ToList();
        var articles = await db.Articles.AsNoTracking().Where(a => idsArticles.Contains(a.Id)).Select(a => new { a.Id, a.Code, a.StockQte }).ToDictionaryAsync(a => a.Id);
        return lignes.Select(l =>
            {
                var t = tarifs[l.TarifId];
                var a = l.ArticleId is { } id ? articles.GetValueOrDefault(id) : null;
                return new OffreFournisseur(t.FournisseurId, t.Nom, l.Reference, l.Designation, l.Marque, l.ReferencesOE,
                    voirPrix ? l.Prix : 0, t.Devise, voirPrix ? l.PrixDA : 0, l.Disponibilite, t.DateUtc, a?.Id, a?.Code, a?.StockQte);
            })
            .OrderBy(o => o.PrixDA).ThenBy(o => o.FournisseurNom).ToList();
    }

    /// <summary>Nos articles dont le coût fournisseur le moins cher (en DA) laisse moins de <paramref name="margeMinimumPct"/> % de marge sur le prix détail.</summary>
    public async Task<IReadOnlyList<AlerteMarge>> AlertesMargeAsync(decimal margeMinimumPct = 20)
    {
        if (!session.Peut(Permissions.PrixAchatVoir)) return [];
        await using var db = await fabrique.CreateDbContextAsync();
        var couts = await db.LignesTarifsFournisseurs.AsNoTracking().Where(l => l.ArticleId != null && l.PrixDA > 0)
            .GroupBy(l => l.ArticleId!.Value).Select(g => new { ArticleId = g.Key, Cout = g.Min(l => l.PrixDA) }).ToListAsync();
        var ids = couts.Select(c => c.ArticleId).ToList();
        var articles = await db.Articles.AsNoTracking().Where(a => ids.Contains(a.Id) && a.Actif && a.PrixDetail > 0)
            .Select(a => new { a.Id, a.Code, a.Designation, a.PrixDetail }).ToDictionaryAsync(a => a.Id);
        return couts.Where(c => articles.ContainsKey(c.ArticleId))
            .Select(c =>
            {
                var a = articles[c.ArticleId];
                return new AlerteMarge(a.Id, a.Code, a.Designation, c.Cout, a.PrixDetail, Math.Round((a.PrixDetail - c.Cout) / a.PrixDetail * 100, 1));
            })
            .Where(x => x.MargePct < margeMinimumPct).OrderBy(x => x.MargePct).ToList();
    }

    private static decimal? Nombre(LigneExcel ligne, string cle) =>
        ligne.Valeurs.TryGetValue(cle, out var v) ? LecteurExcel.Nombre(v) ?? LecteurExcel.LireNombre(LecteurExcel.Texte(v)) : null;

    private static string? Tronquer(string? texte, int longueur) =>
        string.IsNullOrWhiteSpace(texte) ? null : texte.Trim().Length <= longueur ? texte.Trim() : texte.Trim()[..longueur];
}
