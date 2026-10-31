using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;

namespace TruckParts.Services.Catalogue;

/// <summary>Une ligne de résultat de recherche : ce que le vendeur doit voir d'un coup d'œil.</summary>
public sealed record ArticleResultat(
    int Id, string Code, string Designation, string? Marque, string? Famille, string? RefOE, string? CodeBarres,
    decimal Stock, decimal StockMin, string? Emplacement, decimal PrixDetail, EtatArticle Etat, bool Actif)
{
    public bool EnRupture => Stock <= 0;
    public bool SousMinimum => Stock > 0 && Stock < StockMin;
    public string EtatLibelle => Libelles.Etat(Etat);
}

public sealed record FiltreArticles(
    string? Texte = null, int? FamilleId = null, int? MarqueVehiculeId = null, int? ModeleVehiculeId = null,
    bool EnStockSeulement = false, bool InclureInactifs = false, int Maximum = 200);

public sealed record ReferenceSaisie(TypeReference Type, string? Marque, string Numero);

public sealed record CompatibiliteSaisie(int ModeleVehiculeId, int? AnneeDebut, int? AnneeFin, string? Note, string? ModeleNom = null);

public sealed record ComposantSaisie(int ComposantId, decimal Quantite, string? Code = null, string? Designation = null);

/// <summary>Tout le contenu d'une fiche article, pour l'afficher et l'enregistrer.</summary>
public sealed class ArticleFiche
{
    public int? Id { get; set; }
    public string Code { get; set; } = "";
    public string Designation { get; set; } = "";
    public int? FamilleId { get; set; }
    public int? MarqueFabricantId { get; set; }
    public EtatArticle Etat { get; set; } = EtatArticle.Neuf;
    public string Unite { get; set; } = "U";
    public string? CodeBarres { get; set; }
    public int GarantieMois { get; set; }
    public decimal? PoidsKg { get; set; }
    public string? Photo { get; set; }
    public string? Notes { get; set; }

    /// <summary>Null quand l'utilisateur n'a pas le droit de voir les prix d'achat.</summary>
    public decimal? PrixAchatDernier { get; set; }
    public decimal? Pmp { get; set; }
    public decimal PrixDetail { get; set; }
    public decimal PrixGarage { get; set; }
    public decimal PrixRevendeur { get; set; }
    public decimal MontantConsigne { get; set; }

    public bool EstKit { get; set; }
    public decimal StockQte { get; set; }
    public decimal StockMin { get; set; }
    public decimal StockMax { get; set; }

    /// <summary>Seulement à la création : quantité déjà en rayon (mouvement « Stock initial »).</summary>
    public decimal StockInitial { get; set; }
    public bool Actif { get; set; } = true;

    public string? EmplacementPrincipal { get; set; }
    public List<string> EmplacementsSecondaires { get; set; } = [];
    public List<ReferenceSaisie> References { get; set; } = [];
    public List<CompatibiliteSaisie> Compatibilites { get; set; } = [];
    public List<ComposantSaisie> Composants { get; set; } = [];

    public DateTime? CreeLeUtc { get; set; }
    public DateTime? ModifieLeUtc { get; set; }
}

/// <summary>Catalogue des pièces : recherche par toutes les références, fiche article (docs/03 M1).</summary>
public sealed class ArticleService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de créer ou modifier les articles.";
    public const string PrefixeCodeAutomatique = ""; // codes automatiques : 1, 2, 3…

    /// <summary>
    /// Recherche dans le code, la désignation, toutes les références (y compris celles des fournisseurs) et le code-barres.
    /// Les numéros sont comparés sans espaces ni séparateurs, n'importe où dans le numéro.
    /// Plusieurs mots, dans n'importe quel ordre et sans tenir compte des accents : chaque mot doit se retrouver dans la
    /// désignation, le code, une référence, le code-barres, la famille, la marque, un camion compatible ou l'emplacement
    /// (« plaquette man a19 »). Un emplacement se tape avec ou sans tirets ni zéros : « A19 », « A-19 », « A3 » pour A-03.
    /// Les correspondances exactes passent en premier.
    /// </summary>
    public async Task<IReadOnlyList<ArticleResultat>> RechercherAsync(FiltreArticles filtre)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Articles.AsNoTracking();
        if (!filtre.InclureInactifs) requete = requete.Where(a => a.Actif);
        if (filtre.FamilleId is { } familleId)
            requete = requete.Where(a => a.FamilleId == familleId || (a.Famille != null && a.Famille.ParentId == familleId));
        if (filtre.ModeleVehiculeId is { } modeleId)
            requete = requete.Where(a => a.Compatibilites.Any(c => c.ModeleVehiculeId == modeleId));
        else if (filtre.MarqueVehiculeId is { } marqueId)
            requete = requete.Where(a => a.Compatibilites.Any(c => c.ModeleVehicule.MarqueVehiculeId == marqueId));
        if (filtre.EnStockSeulement) requete = requete.Where(a => a.StockQte > 0m);

        var reference = Normalisation.Reference(filtre.Texte);
        var mots = Normalisation.Texte(filtre.Texte).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (mots.Length > 0)
        {
            var listes = await ListesRechercheAsync(db);
            var parDesignation = db.Articles.AsQueryable();
            foreach (var mot in mots)
            {
                var motRef = Normalisation.Reference(mot);
                var numero = motRef.Length >= 2;
                var familles = listes.Familles.Where(f => f.Nom.Contains(mot)).SelectMany(f => f.Ids).Distinct().ToList();
                var marques = listes.Marques.Where(m => m.Nom.Contains(mot)).Select(m => m.Id).ToList();
                var modeles = listes.Modeles.Where(m => m.Nom.Contains(mot)).Select(m => m.Id).ToList();
                var emplacements = listes.Emplacements.Where(e => EmplacementCorrespond(e.Nom, mot)).Select(e => e.Id).ToList();
                parDesignation = parDesignation.Where(a => a.DesignationRecherche.Contains(mot)
                    || (numero && (a.CodeNormalise.Contains(motRef)
                        || (a.CodeBarres != null && a.CodeBarres.Contains(motRef))
                        || a.References.Any(r => r.NumeroNormalise.Contains(motRef))))
                    || (a.FamilleId != null && familles.Contains(a.FamilleId.Value))
                    || (a.MarqueFabricantId != null && marques.Contains(a.MarqueFabricantId.Value))
                    || a.Compatibilites.Any(c => modeles.Contains(c.ModeleVehiculeId))
                    || a.Emplacements.Any(e => emplacements.Contains(e.EmplacementId)));
            }
            var idsDesignation = parDesignation.Select(a => a.Id);

            if (reference.Length > 0)
            {
                var idsReference = db.Articles
                    .Where(a => a.CodeNormalise.Contains(reference)
                        || (a.CodeBarres != null && a.CodeBarres.Contains(reference))
                        || a.References.Any(r => r.NumeroNormalise.Contains(reference))
                        || db.ArticleFournisseurs.Any(af => af.ArticleId == a.Id && af.ReferenceNormalisee.Contains(reference)))
                    .Select(a => a.Id);
                requete = requete.Where(a => idsReference.Contains(a.Id) || idsDesignation.Contains(a.Id));
            }
            else
            {
                requete = requete.Where(a => idsDesignation.Contains(a.Id));
            }
        }

        var avecRang = requete.Select(a => new
        {
            Article = a,
            Rang = reference.Length == 0 ? 2
                : a.CodeNormalise == reference || a.CodeBarres == reference || a.References.Any(r => r.NumeroNormalise == reference)
                    || db.ArticleFournisseurs.Any(af => af.ArticleId == a.Id && af.ReferenceNormalisee == reference) ? 0
                : a.CodeNormalise.StartsWith(reference) || a.References.Any(r => r.NumeroNormalise.StartsWith(reference)) ? 1
                : 2,
        });

        return await avecRang
            .OrderBy(x => x.Rang).ThenBy(x => x.Article.DesignationRecherche).ThenBy(x => x.Article.Code)
            .Take(filtre.Maximum)
            .Select(x => new ArticleResultat(
                x.Article.Id, x.Article.Code, x.Article.Designation,
                x.Article.MarqueFabricant != null ? x.Article.MarqueFabricant.Nom : null,
                x.Article.Famille != null ? x.Article.Famille.Nom : null,
                x.Article.References.Where(r => r.Type == TypeReference.OE).OrderBy(r => r.Id).Select(r => r.Numero).FirstOrDefault(),
                x.Article.CodeBarres,
                x.Article.StockQte, x.Article.StockMin,
                x.Article.Emplacements.Where(e => e.Principal).Select(e => e.Emplacement.Code).FirstOrDefault(),
                x.Article.PrixDetail, x.Article.Etat, x.Article.Actif))
            .ToListAsync();
    }

    private sealed record NomRecherche(int Id, string Nom);
    private sealed record FamilleRecherche(string Nom, int[] Ids);
    private sealed record ListesRecherche(
        IReadOnlyList<FamilleRecherche> Familles, IReadOnlyList<NomRecherche> Marques,
        IReadOnlyList<NomRecherche> Modeles, IReadOnlyList<NomRecherche> Emplacements);

    /// <summary>
    /// Familles (avec leurs sous-familles), marques, modèles de camions (« RENAULT PREMIUM ») et emplacements, aux noms
    /// normalisés : de petites listes lues en mémoire pour savoir à quoi correspond chaque mot tapé.
    /// </summary>
    private static async Task<ListesRecherche> ListesRechercheAsync(TruckPartsDbContext db)
    {
        var familles = await db.Familles.AsNoTracking().Select(f => new { f.Id, f.Nom, f.ParentId }).ToListAsync();
        var marques = await db.MarquesFabricants.AsNoTracking().Select(m => new { m.Id, m.Nom }).ToListAsync();
        var modeles = await db.ModelesVehicules.AsNoTracking().Select(m => new { m.Id, m.Nom, Marque = m.MarqueVehicule.Nom }).ToListAsync();
        var emplacements = await db.Emplacements.AsNoTracking().Select(e => new { e.Id, e.Code }).ToListAsync();
        return new ListesRecherche(
            familles.Select(f => new FamilleRecherche(Normalisation.Texte(f.Nom),
                [f.Id, .. familles.Where(sf => sf.ParentId == f.Id).Select(sf => sf.Id)])).ToList(),
            marques.Select(m => new NomRecherche(m.Id, Normalisation.Texte(m.Nom))).ToList(),
            modeles.Select(m => new NomRecherche(m.Id, Normalisation.Texte($"{m.Marque} {m.Nom}"))).ToList(),
            emplacements.Select(e => new NomRecherche(e.Id, e.Code)).ToList());
    }

    /// <summary>
    /// Un mot désigne-t-il cet emplacement ? Il faut un chiffre (« A19 », « CPT1 ») ou le code exact (« REC »). Les morceaux
    /// sont comparés un à un, les nombres sans leurs zéros : « A19 » et « A-19 » → A-19-2-05, « A3 » → A-03-1.
    /// </summary>
    public static bool EmplacementCorrespond(string code, string mot)
    {
        var cle = Normalisation.Reference(mot);
        if (cle.Length == 0) return false;
        var codeNormalise = Normalisation.Reference(code);
        if (codeNormalise == cle) return true;
        if (!cle.Any(char.IsAsciiDigit)) return false;
        if (codeNormalise.StartsWith(cle, StringComparison.Ordinal)) return true;
        var morceauxCode = Morceaux(code);
        var morceauxMot = Morceaux(mot);
        if (morceauxMot.Count == 0 || morceauxMot.Count > morceauxCode.Count) return false;
        for (var i = 0; i < morceauxMot.Count; i++)
        {
            var (c, m) = (morceauxCode[i], morceauxMot[i]);
            var egal = int.TryParse(c, out var nc) && int.TryParse(m, out var nm) ? nc == nm : c == m;
            if (!egal) return false;
        }
        return true;
    }

    /// <summary>« A-19-2-05 » → A, 19, 2, 05 ; « A19 » → A, 19 (lettres et chiffres séparés).</summary>
    private static List<string> Morceaux(string texte)
    {
        var morceaux = new List<string>();
        var courant = new System.Text.StringBuilder();
        foreach (var c in Normalisation.SansAccents(texte).ToUpperInvariant())
        {
            var lettreOuChiffre = char.IsAsciiLetterOrDigit(c);
            if (courant.Length > 0 && (!lettreOuChiffre || char.IsAsciiDigit(c) != char.IsAsciiDigit(courant[^1])))
            {
                morceaux.Add(courant.ToString());
                courant.Clear();
            }
            if (lettreOuChiffre) courant.Append(c);
        }
        if (courant.Length > 0) morceaux.Add(courant.ToString());
        return morceaux;
    }

    public async Task<ArticleFiche?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var a = await db.Articles.AsNoTracking()
            .Include(x => x.References)
            .Include(x => x.Compatibilites).ThenInclude(c => c.ModeleVehicule).ThenInclude(m => m.MarqueVehicule)
            .Include(x => x.Composants).ThenInclude(c => c.Composant)
            .Include(x => x.Emplacements).ThenInclude(e => e.Emplacement)
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (a is null) return null;

        var voirAchats = session.Peut(Permissions.PrixAchatVoir);
        return new ArticleFiche
        {
            Id = a.Id, Code = a.Code, Designation = a.Designation, FamilleId = a.FamilleId, MarqueFabricantId = a.MarqueFabricantId,
            Etat = a.Etat, Unite = a.Unite, CodeBarres = a.CodeBarres, GarantieMois = a.GarantieMois, PoidsKg = a.PoidsKg,
            Photo = a.Photo, Notes = a.Notes,
            PrixAchatDernier = voirAchats ? a.PrixAchatDernier : null,
            Pmp = voirAchats ? a.Pmp : null,
            PrixDetail = a.PrixDetail, PrixGarage = a.PrixGarage, PrixRevendeur = a.PrixRevendeur, MontantConsigne = a.MontantConsigne,
            EstKit = a.EstKit, StockQte = a.StockQte, StockMin = a.StockMin, StockMax = a.StockMax, Actif = a.Actif,
            EmplacementPrincipal = a.Emplacements.FirstOrDefault(e => e.Principal)?.Emplacement.Code,
            EmplacementsSecondaires = a.Emplacements.Where(e => !e.Principal).Select(e => e.Emplacement.Code).Order().ToList(),
            References = a.References.OrderBy(r => r.Type).ThenBy(r => r.Id).Select(r => new ReferenceSaisie(r.Type, r.Marque, r.Numero)).ToList(),
            Compatibilites = a.Compatibilites
                .OrderBy(c => c.ModeleVehicule.MarqueVehicule.Nom).ThenBy(c => c.ModeleVehicule.Nom)
                .Select(c => new CompatibiliteSaisie(c.ModeleVehiculeId, c.AnneeDebut, c.AnneeFin, c.Note,
                    $"{c.ModeleVehicule.MarqueVehicule.Nom} {c.ModeleVehicule.Nom}")).ToList(),
            Composants = a.Composants.OrderBy(c => c.Composant.Code)
                .Select(c => new ComposantSaisie(c.ComposantId, c.Quantite, c.Composant.Code, c.Composant.Designation)).ToList(),
            CreeLeUtc = a.CreeLeUtc, ModifieLeUtc = a.ModifieLeUtc,
        };
    }

    /// <summary>Crée (Id vide) ou modifie un article. Renvoie son identifiant.</summary>
    public async Task<Resultat<int>> EnregistrerAsync(ArticleFiche fiche)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        if (Valider(fiche) is { } erreur) return Resultat<int>.Echec(erreur);
        var estNouveau = fiche.Id is null;
        if (estNouveau && fiche.StockInitial != 0 && !session.Peut(Permissions.StockAjuster))
            return Resultat<int>.Echec("Vous n'avez pas le droit de saisir du stock : laissez le stock initial à 0.");

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        Article article;
        if (estNouveau)
        {
            article = new Article { CreeLeUtc = horloge.GetUtcNow().UtcDateTime };
            db.Articles.Add(article);
        }
        else
        {
            var existant = await db.Articles
                .Include(x => x.References).Include(x => x.Compatibilites).Include(x => x.Composants).Include(x => x.Emplacements)
                .AsSplitQuery()
                .SingleOrDefaultAsync(x => x.Id == fiche.Id);
            if (existant is null) return Resultat<int>.Echec("Article introuvable.");
            article = existant;
        }

        // Code : attribué automatiquement (1, 2, 3…), ou repris d'un import.
        var code = NormaliserCode(fiche.Code);
        if (code.Length == 0) code = await ProchainCodeAutomatiqueAsync(db);
        if (await db.Articles.AnyAsync(a => a.Code == code && a.Id != article.Id))
            return Resultat<int>.Echec($"Le code « {code} » est déjà utilisé par un autre article.");
        var codeBarres = NormaliserCodeBarres(fiche.CodeBarres);
        if (codeBarres is not null && await db.Articles.AnyAsync(a => a.CodeBarres == codeBarres && a.Id != article.Id))
            return Resultat<int>.Echec($"Le code-barres « {codeBarres} » est déjà utilisé par un autre article.");

        if (fiche.FamilleId is { } familleId && !await db.Familles.AnyAsync(f => f.Id == familleId))
            return Resultat<int>.Echec("Famille introuvable.");
        if (fiche.MarqueFabricantId is { } marqueId && !await db.MarquesFabricants.AnyAsync(m => m.Id == marqueId))
            return Resultat<int>.Echec("Marque introuvable.");

        var modeles = fiche.Compatibilites.Select(c => c.ModeleVehiculeId).Distinct().ToList();
        if (await db.ModelesVehicules.CountAsync(m => modeles.Contains(m.Id)) != modeles.Count)
            return Resultat<int>.Echec("Un des modèles de camion n'existe plus.");

        if (fiche.EstKit && await VerifierKitAsync(db, article.Id, fiche.Composants) is { } erreurKit)
            return Resultat<int>.Echec(erreurKit);

        // Un emplacement tapé qui n'existe pas encore est créé (comme à l'import Excel) ; un emplacement désactivé est
        // réactivé. Le magasin n'a pas à passer d'abord par l'écran « Emplacements ».
        var emplacements = new List<ArticleEmplacement>();
        var choisis = new List<Emplacement>();
        async Task<Resultat?> AjouterEmplacementAsync(string code, bool principal)
        {
            var emplacement = await EmplacementService.TrouverAsync(db, code, creerSiAbsent: true);
            if (emplacement is null)
                return Resultat.Echec($"Emplacement « {CodesEmplacement.Simplifier(code)} » trop long (30 caractères au plus).");
            emplacement.Actif = true;
            if (choisis.Contains(emplacement)) return null;
            choisis.Add(emplacement);
            emplacements.Add(emplacement.Id == 0
                ? new ArticleEmplacement { Emplacement = emplacement, Principal = principal }
                : new ArticleEmplacement { EmplacementId = emplacement.Id, Principal = principal });
            return null;
        }
        if (!string.IsNullOrWhiteSpace(fiche.EmplacementPrincipal) && await AjouterEmplacementAsync(fiche.EmplacementPrincipal, true) is { } erreurPrincipal)
            return Resultat<int>.Echec(erreurPrincipal.Erreur!);
        foreach (var codeSecondaire in fiche.EmplacementsSecondaires.Where(c => !string.IsNullOrWhiteSpace(c)))
            if (await AjouterEmplacementAsync(codeSecondaire, false) is { } erreurSecondaire)
                return Resultat<int>.Echec(erreurSecondaire.Erreur!);

        var avant = estNouveau ? null : Instantane(article);
        var voirAchats = session.Peut(Permissions.PrixAchatVoir);

        article.Code = code;
        article.CodeNormalise = Normalisation.Reference(code);
        article.Designation = fiche.Designation.Trim();
        article.DesignationRecherche = Normalisation.Texte(fiche.Designation);
        article.FamilleId = fiche.FamilleId;
        article.MarqueFabricantId = fiche.MarqueFabricantId;
        article.Etat = fiche.Etat;
        article.Unite = string.IsNullOrWhiteSpace(fiche.Unite) ? "U" : fiche.Unite.Trim();
        article.CodeBarres = codeBarres;
        article.GarantieMois = fiche.GarantieMois;
        article.PoidsKg = fiche.PoidsKg;
        article.Photo = Outils.Nettoyer(fiche.Photo);
        article.Notes = Outils.Nettoyer(fiche.Notes);
        if (voirAchats && fiche.PrixAchatDernier is { } prixAchat)
        {
            article.PrixAchatDernier = prixAchat;
            if (article.Pmp == 0 && article.StockQte <= 0) article.Pmp = prixAchat;
        }
        article.PrixDetail = fiche.PrixDetail;
        article.PrixGarage = fiche.PrixGarage;
        article.PrixRevendeur = fiche.PrixRevendeur;
        article.MontantConsigne = fiche.MontantConsigne;
        article.EstKit = fiche.EstKit;
        article.StockMin = fiche.StockMin;
        article.StockMax = fiche.StockMax;
        article.Actif = fiche.Actif;
        article.ModifieLeUtc = horloge.GetUtcNow().UtcDateTime;

        article.References.Clear();
        article.References.AddRange(NettoyerReferences(fiche.References).Select(r => new ArticleReference
        {
            Type = r.Type, Marque = r.Marque?.Trim() ?? "", Numero = r.Numero.Trim(), NumeroNormalise = Normalisation.Reference(r.Numero),
        }));
        article.Compatibilites.Clear();
        article.Compatibilites.AddRange(fiche.Compatibilites
            .DistinctBy(c => (c.ModeleVehiculeId, c.AnneeDebut, c.AnneeFin))
            .Select(c => new ArticleCompatibilite
            {
                ModeleVehiculeId = c.ModeleVehiculeId, AnneeDebut = c.AnneeDebut, AnneeFin = c.AnneeFin, Note = Outils.Nettoyer(c.Note),
            }));
        // Clés composées : on met à jour les lignes en place plutôt que de les supprimer et les recréer.
        var composantsVoulus = fiche.EstKit ? fiche.Composants : [];
        article.Composants.RemoveAll(k => composantsVoulus.All(c => c.ComposantId != k.ComposantId));
        foreach (var c in composantsVoulus)
        {
            var ligne = article.Composants.FirstOrDefault(k => k.ComposantId == c.ComposantId);
            if (ligne is null) article.Composants.Add(new KitComposant { ComposantId = c.ComposantId, Quantite = c.Quantite });
            else ligne.Quantite = c.Quantite;
        }
        var retires = article.Emplacements.Where(e => emplacements.All(v => v.Emplacement is not null || v.EmplacementId != e.EmplacementId)).ToList();
        foreach (var e in emplacements)
        {
            var ligne = e.Emplacement is not null ? null : article.Emplacements.FirstOrDefault(x => x.EmplacementId == e.EmplacementId);
            if (ligne is null) article.Emplacements.Add(e);
            else ligne.Principal = e.Principal;
        }
        StockService.ReporterVersPrincipal(db, article, retires, session, horloge.GetUtcNow().UtcDateTime);
        article.Emplacements.RemoveAll(retires.Contains);

        if (estNouveau && fiche.StockInitial != 0)
            StockService.Appliquer(db, article, fiche.StockInitial, TypeMouvement.StockInitial, article.PrixAchatDernier,
                "Saisie à la création de l'article", null, session, horloge.GetUtcNow().UtcDateTime);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        if (estNouveau)
        {
            await audit.EnregistrerAsync(AuditActions.ArticleCree, "Article", article.Id.ToString(), $"{article.Code} — {article.Designation}");
        }
        else
        {
            var apres = Instantane(article);
            var anciens = avant!;
            var changes = anciens.Where(kv => apres[kv.Key] != kv.Value).Select(kv => kv.Key).ToList();
            var prix = new[] { "Prix détail", "Prix garage", "Prix revendeur", "Prix d'achat", "Consigne" };
            var prixChanges = changes.Where(prix.Contains).Select(c => $"{c} {anciens[c]} → {apres[c]}").ToList();
            var autres = changes.Where(c => !prix.Contains(c)).ToList();
            if (prixChanges.Count > 0)
                await audit.EnregistrerAsync(AuditActions.PrixModifies, "Article", article.Id.ToString(), $"{article.Code} : {string.Join(", ", prixChanges)}");
            if (autres.Count > 0)
                await audit.EnregistrerAsync(AuditActions.ArticleModifie, "Article", article.Id.ToString(), $"{article.Code} : {string.Join(", ", autres)}");
        }
        return Resultat<int>.Succes(article.Id);
    }

    /// <summary>Code interne mis en forme : majuscules, sans espaces autour, espaces intérieurs simples.</summary>
    public static string NormaliserCode(string? code) =>
        string.Join(' ', (code ?? "").Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public static string? NormaliserCodeBarres(string? codeBarres)
    {
        var c = string.Concat((codeBarres ?? "").Where(ch => !char.IsWhiteSpace(ch)));
        return c.Length == 0 ? null : c.ToUpperInvariant();
    }

    internal static async Task<string> ProchainCodeAutomatiqueAsync(TruckPartsDbContext db)
    {
        // Compteur « ART » (année 0) ; on saute un code déjà pris à la main.
        var compteur = db.Compteurs.Local.FirstOrDefault(c => c.TypeDocument == "ART" && c.Annee == 0)
            ?? await db.Compteurs.SingleOrDefaultAsync(c => c.TypeDocument == "ART" && c.Annee == 0);
        if (compteur is null)
        {
            compteur = new Compteur { TypeDocument = "ART", Annee = 0 };
            db.Compteurs.Add(compteur);
        }
        string code;
        do
        {
            compteur.Dernier++;
            code = $"{PrefixeCodeAutomatique}{compteur.Dernier}";
        }
        while (db.Articles.Local.Any(a => a.Code == code) || await db.Articles.AnyAsync(a => a.Code == code));
        return code;
    }

    private static string? Valider(ArticleFiche f)
    {
        if (string.IsNullOrWhiteSpace(f.Designation)) return "Indiquez la désignation de l'article.";
        if (f.Designation.Trim().Length > 200) return "La désignation est trop longue (200 caractères au plus).";
        if (NormaliserCode(f.Code).Length > 40) return "Le code est trop long (40 caractères au plus).";
        if ((NormaliserCodeBarres(f.CodeBarres)?.Length ?? 0) > 40) return "Le code-barres est trop long.";
        if (f.Unite?.Trim().Length > 10) return "L'unité est trop longue (ex. U, L, KG, M, JEU).";
        if (new[] { f.PrixDetail, f.PrixGarage, f.PrixRevendeur, f.MontantConsigne, f.PrixAchatDernier ?? 0 }.Any(p => p < 0))
            return "Les prix ne peuvent pas être négatifs.";
        if (f.StockMin < 0 || f.StockMax < 0) return "Les stocks minimum et maximum ne peuvent pas être négatifs.";
        if (f.StockMax > 0 && f.StockMin > f.StockMax) return "Le stock minimum doit être plus petit que le stock maximum.";
        if (f.StockInitial < 0) return "Le stock initial ne peut pas être négatif.";
        if (f.GarantieMois is < 0 or > 120) return "La garantie est en mois, de 0 à 120.";
        if (f.PoidsKg < 0) return "Le poids ne peut pas être négatif.";
        if (f.Etat != EtatArticle.EchangeStandard && f.MontantConsigne > 0)
            return "La consigne ne s'applique qu'aux pièces en échange standard.";

        var references = NettoyerReferences(f.References).ToList();
        if (references.Any(r => Normalisation.Reference(r.Numero).Length == 0))
            return "Une référence ne contient ni lettre ni chiffre.";
        if (references.Any(r => r.Numero.Trim().Length > 60 || (r.Marque?.Trim().Length ?? 0) > 80))
            return "Une référence est trop longue.";
        var doublon = references.GroupBy(r => (r.Type, Normalisation.Reference(r.Numero))).FirstOrDefault(g => g.Count() > 1);
        if (doublon is not null) return $"La référence « {doublon.First().Numero} » est saisie deux fois.";

        foreach (var c in f.Compatibilites)
        {
            if (c.AnneeDebut is < 1950 or > 2100 || c.AnneeFin is < 1950 or > 2100) return "Les années de compatibilité vont de 1950 à 2100.";
            if (c.AnneeDebut > c.AnneeFin) return "Dans une compatibilité, l'année de début doit être avant l'année de fin.";
        }

        if (f.EstKit)
        {
            if (f.Composants.Count == 0) return "Un kit doit avoir au moins un composant.";
            if (f.Composants.Any(c => c.Quantite <= 0)) return "La quantité de chaque composant doit être positive.";
            if (f.Composants.GroupBy(c => c.ComposantId).Any(g => g.Count() > 1)) return "Un composant est en double dans le kit.";
            if (f.Id is { } id && f.Composants.Any(c => c.ComposantId == id)) return "Un kit ne peut pas se contenir lui-même.";
        }
        return null;
    }

    private static IEnumerable<ReferenceSaisie> NettoyerReferences(IEnumerable<ReferenceSaisie> references) =>
        references.Where(r => !string.IsNullOrWhiteSpace(r.Numero));

    /// <summary>Refuse les composants inconnus et les boucles (un composant qui contient déjà ce kit).</summary>
    private static async Task<string?> VerifierKitAsync(TruckPartsDbContext db, int kitId, List<ComposantSaisie> composants)
    {
        var ids = composants.Select(c => c.ComposantId).ToList();
        if (await db.Articles.CountAsync(a => ids.Contains(a.Id)) != ids.Count) return "Un des composants du kit n'existe plus.";
        if (kitId == 0) return null;

        var aVisiter = new Queue<int>(ids);
        var vus = new HashSet<int>();
        while (aVisiter.TryDequeue(out var id))
        {
            if (id == kitId) return "Ce kit contiendrait lui-même (un composant est un kit qui le contient déjà).";
            if (!vus.Add(id)) continue;
            foreach (var sous in await db.KitComposants.Where(k => k.KitId == id).Select(k => k.ComposantId).ToListAsync())
                aVisiter.Enqueue(sous);
        }
        return null;
    }

    /// <summary>Valeurs suivies dans le journal d'audit, pour dire ce qui a changé.</summary>
    private static Dictionary<string, string> Instantane(Article a)
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        string Prix(decimal p) => p.ToString("N2", fr);
        return new()
        {
            ["Code"] = a.Code,
            ["Désignation"] = a.Designation,
            ["Famille"] = a.FamilleId?.ToString() ?? "",
            ["Marque"] = a.MarqueFabricantId?.ToString() ?? "",
            ["État"] = a.Etat.ToString(),
            ["Code-barres"] = a.CodeBarres ?? "",
            ["Garantie"] = a.GarantieMois.ToString(),
            ["Prix détail"] = Prix(a.PrixDetail),
            ["Prix garage"] = Prix(a.PrixGarage),
            ["Prix revendeur"] = Prix(a.PrixRevendeur),
            ["Prix d'achat"] = Prix(a.PrixAchatDernier),
            ["Consigne"] = Prix(a.MontantConsigne),
            ["Stock min/max"] = $"{a.StockMin}/{a.StockMax}",
            ["Kit"] = a.EstKit.ToString(),
            ["Actif"] = a.Actif ? "actif" : "désactivé",
            ["Références"] = string.Join("|", a.References.Select(r => $"{r.Type}:{r.NumeroNormalise}").Order()),
            ["Compatibilités"] = string.Join("|", a.Compatibilites.Select(c => $"{c.ModeleVehiculeId}:{c.AnneeDebut}-{c.AnneeFin}").Order()),
            ["Composants"] = string.Join("|", a.Composants.Select(c => $"{c.ComposantId}x{c.Quantite}").Order()),
            ["Emplacements"] = string.Join("|", a.Emplacements.Select(e => $"{e.EmplacementId}{(e.Principal ? "*" : "")}").Order()),
        };
    }
}
