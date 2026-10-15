using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Rapports;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Stock;

public sealed record InventaireResume(
    int Id, string Numero, string Libelle, PerimetreInventaire Perimetre, string? PerimetreValeur, StatutInventaire Statut,
    DateTime CreeLeUtc, DateTime? ValideLeUtc, string NomUtilisateur, int Lignes, int Comptees, int Ecarts, decimal ValeurEcarts)
{
    public string StatutLibelle => Statut switch
    {
        StatutInventaire.EnCours => "En cours",
        StatutInventaire.Valide => "Validé",
        _ => "Annulé",
    };
    public string Avancement => $"{Comptees} / {Lignes}";
}

public sealed record LigneInventaireDetail(
    int Id, int ArticleId, string Code, string Designation, string? Emplacement, decimal QuantiteTheorique, decimal? QuantiteComptee,
    DateTime? CompteeLeUtc, string? CompteePar, decimal CoutUnitaire, bool Ajoutee)
{
    public bool Comptee => QuantiteComptee is not null;
    public decimal? Ecart => QuantiteComptee - QuantiteTheorique;
    public decimal? ValeurEcart => Ecart * CoutUnitaire;
}

public sealed record InventaireDetail(InventaireResume Resume, string? Note, IReadOnlyList<LigneInventaireDetail> Lignes);

/// <summary>Une allée et la date de son dernier inventaire validé (comptage tournant : une allée par semaine…).</summary>
public sealed record AlleeInventaire(string Allee, int Articles, DateTime? DernierInventaireUtc);

/// <summary>
/// Inventaires (docs/09 §7, docs/08 §3.23) : liste des articles à compter (tout, une zone, une allée, une famille) dans
/// l'ordre de passage, comptage au scanner, fiche de comptage, puis validation : chaque écart devient un mouvement
/// « Inventaire ». Le stock « théorique » d'une ligne est relevé au moment où elle est comptée : les ventes faites
/// pendant l'inventaire (magasin ouvert) ne sont pas perdues.
/// </summary>
public sealed class InventaireService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de faire les inventaires.";
    public const string PrefixeNumero = "INV";

    public async Task<Resultat<int>> CreerAsync(string? libelle, PerimetreInventaire perimetre, string? valeur)
    {
        if (!session.Peut(Permissions.InventaireGerer)) return Resultat<int>.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var articles = db.Articles.AsNoTracking().Where(a => a.Actif);
        var cle = valeur?.Trim().ToUpperInvariant();
        switch (perimetre)
        {
            case PerimetreInventaire.Zone:
                if (string.IsNullOrWhiteSpace(cle)) return Resultat<int>.Echec("Choisissez la zone à compter.");
                articles = articles.Where(a => a.Emplacements.Any(e => e.Principal && e.Emplacement.Zone.Code == cle));
                break;
            case PerimetreInventaire.Allee:
                if (string.IsNullOrWhiteSpace(cle)) return Resultat<int>.Echec("Choisissez l'allée à compter.");
                articles = articles.Where(a => a.Emplacements.Any(e => e.Principal && e.Emplacement.Allee == cle));
                break;
            case PerimetreInventaire.Famille:
                if (!int.TryParse(valeur, out var familleId)) return Resultat<int>.Echec("Choisissez la famille à compter.");
                articles = articles.Where(a => a.FamilleId == familleId || (a.Famille != null && a.Famille.ParentId == familleId));
                break;
        }
        var lignes = await articles.Select(a => new
        {
            a.Id, a.Code, a.Designation, a.StockQte, a.Pmp,
            Emplacement = a.Emplacements.Where(e => e.Principal).Select(e => new { e.Emplacement.Code, e.Emplacement.OrdreParcours }).FirstOrDefault(),
        }).ToListAsync();
        if (lignes.Count == 0) return Resultat<int>.Echec("Aucun article dans ce périmètre.");
        if (await db.Inventaires.AnyAsync(i => i.Statut == StatutInventaire.EnCours && i.Perimetre == perimetre && i.PerimetreValeur == cle))
            return Resultat<int>.Echec("Un inventaire de ce périmètre est déjà en cours : terminez-le ou annulez-le d'abord.");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var inventaire = new Inventaire
        {
            Numero = await NumerotationService.PrendreAsync(db, PrefixeNumero, maintenant.Year), Perimetre = perimetre, PerimetreValeur = cle,
            Libelle = string.IsNullOrWhiteSpace(libelle) ? LibelleParDefaut(perimetre, cle, maintenant) : libelle.Trim(),
            CreeLeUtc = maintenant, NomUtilisateur = session.NomUtilisateur,
        };
        inventaire.Lignes.AddRange(lignes.OrderBy(l => l.Emplacement?.OrdreParcours ?? int.MaxValue).ThenBy(l => l.Emplacement?.Code).ThenBy(l => l.Code)
            .Select(l => new LigneInventaire
            {
                ArticleId = l.Id, Code = l.Code, Designation = l.Designation, Emplacement = l.Emplacement?.Code, OrdreParcours = l.Emplacement?.OrdreParcours ?? int.MaxValue,
                QuantiteTheorique = l.StockQte, CoutUnitaire = l.Pmp,
            }));
        db.Inventaires.Add(inventaire);
        await db.SaveChangesAsync();
        return Resultat<int>.Succes(inventaire.Id);
    }

    public async Task<IReadOnlyList<InventaireResume>> ListerAsync(int maximum = 200)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var inventaires = await db.Inventaires.AsNoTracking().Include(i => i.Lignes).OrderByDescending(i => i.CreeLeUtc).Take(maximum).ToListAsync();
        return inventaires.Select(Resume).ToList();
    }

    public async Task<InventaireDetail?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var i = await db.Inventaires.AsNoTracking().Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Id == id);
        if (i is null) return null;
        return new InventaireDetail(Resume(i), i.Note, i.Lignes.OrderBy(l => l.OrdreParcours).ThenBy(l => l.Emplacement).ThenBy(l => l.Code)
            .Select(l => new LigneInventaireDetail(l.Id, l.ArticleId, l.Code, l.Designation, l.Emplacement, l.QuantiteTheorique, l.QuantiteComptee,
                l.CompteeLeUtc, l.CompteePar, l.CoutUnitaire, l.Ajoutee)).ToList());
    }

    /// <summary>
    /// Compte un article (scan du code, de la référence ou du code-barres). Avec <paramref name="ajouter"/>, la quantité
    /// s'ajoute à celle déjà comptée (même pièce trouvée à deux endroits). Un article hors liste est ajouté à l'inventaire.
    /// </summary>
    public async Task<Resultat<LigneInventaireDetail>> CompterAsync(int inventaireId, string codeOuReference, decimal quantite, bool ajouter = false)
    {
        if (!session.Peut(Permissions.InventaireGerer)) return Resultat<LigneInventaireDetail>.Echec(Refus);
        if (quantite < 0) return Resultat<LigneInventaireDetail>.Echec("La quantité comptée ne peut pas être négative.");
        await using var db = await fabrique.CreateDbContextAsync();
        var inventaire = await db.Inventaires.Include(i => i.Lignes).SingleOrDefaultAsync(i => i.Id == inventaireId);
        if (inventaire is null) return Resultat<LigneInventaireDetail>.Echec("Inventaire introuvable.");
        if (inventaire.Statut != StatutInventaire.EnCours) return Resultat<LigneInventaireDetail>.Echec("Cet inventaire est terminé.");

        var article = await TrouverAsync(db, codeOuReference);
        if (article is null) return Resultat<LigneInventaireDetail>.Echec($"Aucun article ne correspond à « {codeOuReference.Trim()} ».");

        var ligne = inventaire.Lignes.FirstOrDefault(l => l.ArticleId == article.Id);
        if (ligne is null)
        {
            var emplacement = await db.ArticleEmplacements.AsNoTracking().Where(e => e.ArticleId == article.Id && e.Principal)
                .Select(e => new { e.Emplacement.Code, e.Emplacement.OrdreParcours }).FirstOrDefaultAsync();
            ligne = new LigneInventaire
            {
                ArticleId = article.Id, Code = article.Code, Designation = article.Designation, Emplacement = emplacement?.Code,
                OrdreParcours = emplacement?.OrdreParcours ?? int.MaxValue, Ajoutee = true,
            };
            inventaire.Lignes.Add(ligne);
        }
        // Le stock de l'application au moment du comptage : c'est par rapport à lui que l'écart se calcule.
        ligne.QuantiteTheorique = article.StockQte;
        ligne.CoutUnitaire = article.Pmp;
        ligne.QuantiteComptee = ajouter && ligne.QuantiteComptee is { } deja ? deja + quantite : quantite;
        ligne.CompteeLeUtc = horloge.GetUtcNow().UtcDateTime;
        ligne.CompteePar = session.NomUtilisateur;
        await db.SaveChangesAsync();
        return Resultat<LigneInventaireDetail>.Succes(new LigneInventaireDetail(ligne.Id, ligne.ArticleId, ligne.Code, ligne.Designation, ligne.Emplacement,
            ligne.QuantiteTheorique, ligne.QuantiteComptee, ligne.CompteeLeUtc, ligne.CompteePar, ligne.CoutUnitaire, ligne.Ajoutee));
    }

    /// <summary>Annule le comptage d'une ligne (erreur de saisie).</summary>
    public async Task<Resultat> EffacerComptageAsync(int inventaireId, int ligneId)
    {
        if (!session.Peut(Permissions.InventaireGerer)) return Resultat.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var ligne = await db.LignesInventaires.SingleOrDefaultAsync(l => l.Id == ligneId && l.InventaireId == inventaireId);
        var inventaire = await db.Inventaires.SingleOrDefaultAsync(i => i.Id == inventaireId);
        if (ligne is null || inventaire is null) return Resultat.Echec("Ligne introuvable.");
        if (inventaire.Statut != StatutInventaire.EnCours) return Resultat.Echec("Cet inventaire est terminé.");
        ligne.QuantiteComptee = null;
        ligne.CompteeLeUtc = null;
        ligne.CompteePar = null;
        await db.SaveChangesAsync();
        return Resultat.Succes;
    }

    /// <summary>
    /// Valide l'inventaire : chaque écart compté devient un mouvement « Inventaire ». Les lignes non comptées sont laissées
    /// telles quelles, ou mises à zéro avec <paramref name="nonComptesAZero"/> (inventaire complet : ce qu'on n'a pas trouvé n'est plus là).
    /// </summary>
    public async Task<Resultat> ValiderAsync(int inventaireId, bool nonComptesAZero)
    {
        if (!session.Peut(Permissions.InventaireGerer)) return Resultat.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var inventaire = await db.Inventaires.Include(i => i.Lignes).SingleOrDefaultAsync(i => i.Id == inventaireId);
        if (inventaire is null) return Resultat.Echec("Inventaire introuvable.");
        if (inventaire.Statut != StatutInventaire.EnCours) return Resultat.Echec("Cet inventaire est déjà terminé.");
        if (inventaire.Lignes.All(l => l.QuantiteComptee is null) && !nonComptesAZero) return Resultat.Echec("Aucune ligne n'a été comptée.");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var motif = $"Inventaire {inventaire.Numero}";
        decimal valeur = 0;
        var ecarts = 0;
        foreach (var l in inventaire.Lignes.OrderBy(l => l.OrdreParcours).ThenBy(l => l.Emplacement).ThenBy(l => l.Code))
        {
            var article = await db.Articles.SingleAsync(a => a.Id == l.ArticleId);
            if (l.QuantiteComptee is null)
            {
                if (!nonComptesAZero) continue;
                // Pas trouvé : on part du stock d'aujourd'hui.
                l.QuantiteTheorique = article.StockQte;
                l.CoutUnitaire = article.Pmp;
                l.QuantiteComptee = 0;
            }
            var ecart = l.QuantiteComptee.Value - l.QuantiteTheorique;
            if (ecart == 0) continue;
            StockService.Appliquer(db, article, ecart, TypeMouvement.Inventaire, 0, motif, inventaire.Numero, session, maintenant);
            valeur += ecart * l.CoutUnitaire;
            ecarts++;
        }
        inventaire.Statut = StatutInventaire.Valide;
        inventaire.ValideLeUtc = maintenant;
        inventaire.NomValidePar = session.NomUtilisateur;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.InventaireValide, "Inventaire", inventaire.Id.ToString(),
            $"{inventaire.Numero} « {inventaire.Libelle} » : {ecarts} écart(s), valeur {valeur:#,0.00} DA" + (nonComptesAZero ? " (non comptés mis à zéro)" : ""));
        return Resultat.Succes;
    }

    public async Task<Resultat> AnnulerAsync(int inventaireId)
    {
        if (!session.Peut(Permissions.InventaireGerer)) return Resultat.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var inventaire = await db.Inventaires.SingleOrDefaultAsync(i => i.Id == inventaireId);
        if (inventaire is null) return Resultat.Echec("Inventaire introuvable.");
        if (inventaire.Statut != StatutInventaire.EnCours) return Resultat.Echec("Cet inventaire est déjà terminé.");
        inventaire.Statut = StatutInventaire.Annule;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.InventaireAnnule, "Inventaire", inventaire.Id.ToString(), inventaire.Numero);
        return Resultat.Succes;
    }

    /// <summary>Allées du magasin et leur dernier inventaire : pour choisir la prochaine à compter.</summary>
    public async Task<IReadOnlyList<AlleeInventaire>> AlleesAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var allees = await db.ArticleEmplacements.AsNoTracking().Where(e => e.Principal && e.Emplacement.Allee != null)
            .GroupBy(e => e.Emplacement.Allee!).Select(g => new { Allee = g.Key, Articles = g.Count() }).ToListAsync();
        var derniers = await db.Inventaires.AsNoTracking().Where(i => i.Perimetre == PerimetreInventaire.Allee && i.Statut == StatutInventaire.Valide)
            .GroupBy(i => i.PerimetreValeur!).Select(g => new { Allee = g.Key, Date = g.Max(i => i.ValideLeUtc) }).ToListAsync();
        var complet = await db.Inventaires.AsNoTracking().Where(i => i.Perimetre == PerimetreInventaire.Tout && i.Statut == StatutInventaire.Valide)
            .MaxAsync(i => (DateTime?)i.ValideLeUtc);
        return allees.Select(a =>
        {
            var date = derniers.FirstOrDefault(d => d.Allee == a.Allee)?.Date;
            if (complet is { } c && (date is null || c > date)) date = c;
            return new AlleeInventaire(a.Allee, a.Articles, date);
        }).OrderBy(a => a.DernierInventaireUtc ?? DateTime.MinValue).ThenBy(a => a.Allee).ToList();
    }

    /// <summary>
    /// Fiche de comptage (docs/08 §3.23) : articles dans l'ordre de passage, une case « Compté » à remplir à la main.
    /// Sans <paramref name="avecTheorique"/>, le stock de l'application n'est pas imprimé (comptage « à l'aveugle », plus juste).
    /// </summary>
    public async Task<TableauRapport?> FicheAsync(int inventaireId, bool avecTheorique)
    {
        var d = await LireAsync(inventaireId);
        if (d is null) return null;
        var colonnes = new List<ColonneRapport> { new("Emplacement", FormatValeur.Texte, 22), new("Code", FormatValeur.Texte, 22), new("Désignation", FormatValeur.Texte, 62) };
        if (avecTheorique) colonnes.Add(new("Stock appli.", FormatValeur.Quantite, 16));
        colonnes.Add(new("Compté", FormatValeur.Texte, 20));
        colonnes.Add(new("Remarque", FormatValeur.Texte, 30));
        var lignes = d.Lignes.Select(l =>
        {
            var r = new List<object?> { l.Emplacement ?? "—", l.Code, l.Designation };
            if (avecTheorique) r.Add(l.QuantiteTheorique);
            r.Add(l.QuantiteComptee is { } q ? Impression.FormatImpression.Quantite(q) : "");
            r.Add("");
            return (IReadOnlyList<object?>)r;
        }).ToList();
        return new TableauRapport(TypeRapport.FicheInventaire, $"Fiche d'inventaire {d.Resume.Numero}", d.Resume.Libelle, colonnes, lignes, null,
            $"Créé le {Impression.FormatImpression.Date(d.Resume.CreeLeUtc)} par {d.Resume.NomUtilisateur} · {d.Lignes.Count} articles · Compté par : ____________");
    }

    // ---------- Interne ----------

    private static async Task<Article?> TrouverAsync(TruckPartsDbContext db, string texte)
    {
        var brut = texte.Trim();
        var cle = Normalisation.Reference(brut);
        if (cle.Length == 0) return null;
        return await db.Articles.FirstOrDefaultAsync(a => a.CodeNormalise == cle)
            ?? await db.Articles.FirstOrDefaultAsync(a => a.CodeBarres == brut)
            ?? await db.Articles.FirstOrDefaultAsync(a => a.References.Any(r => r.NumeroNormalise == cle))
            ?? await db.ArticleFournisseurs.Where(f => f.ReferenceNormalisee == cle).Select(f => f.Article).FirstOrDefaultAsync();
    }

    private static string LibelleParDefaut(PerimetreInventaire perimetre, string? valeur, DateTime maintenantUtc) => perimetre switch
    {
        PerimetreInventaire.Tout => $"Inventaire complet du {maintenantUtc:dd/MM/yyyy}",
        PerimetreInventaire.Zone => $"Zone {valeur}",
        PerimetreInventaire.Allee => $"Allée {valeur}",
        _ => "Famille",
    };

    private static InventaireResume Resume(Inventaire i)
    {
        var comptees = i.Lignes.Where(l => l.QuantiteComptee is not null).ToList();
        var ecarts = comptees.Where(l => l.QuantiteComptee != l.QuantiteTheorique).ToList();
        return new InventaireResume(i.Id, i.Numero, i.Libelle, i.Perimetre, i.PerimetreValeur, i.Statut, i.CreeLeUtc, i.ValideLeUtc, i.NomUtilisateur,
            i.Lignes.Count, comptees.Count, ecarts.Count, Math.Round(ecarts.Sum(l => (l.QuantiteComptee!.Value - l.QuantiteTheorique) * l.CoutUnitaire), 2));
    }
}
