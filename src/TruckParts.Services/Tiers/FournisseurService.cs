using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Tiers;

public sealed record FournisseurResume(
    int Id, string Code, string Nom, string? Telephone, string? Ville, string Pays, bool EstImport, string Devise,
    bool Actif, decimal Solde, int NombreArticles)
{
    public string Origine => EstImport ? "Import" : "Local";
}

public sealed record FiltreFournisseurs(string? Texte = null, bool ImportSeulement = false, bool InclureInactifs = false, int Maximum = 300);

/// <summary>Un article chez un fournisseur. Le prix est null pour qui n'a pas le droit de voir les prix d'achat.</summary>
public sealed record ArticleFourni(
    int ArticleId, string ArticleCode, string ArticleDesignation, int FournisseurId, string FournisseurCode, string FournisseurNom,
    string? ReferenceFournisseur, decimal? DernierPrix, int? DelaiJours, bool Prefere);

public sealed class FournisseurFiche
{
    public int? Id { get; set; }
    public string Code { get; set; } = "";
    public string Nom { get; set; } = "";
    public string? Contact { get; set; }
    public string? Telephone { get; set; }
    public string? Telephone2 { get; set; }
    public string? Email { get; set; }
    public string? Adresse { get; set; }
    public string? Ville { get; set; }
    public string Pays { get; set; } = "Algérie";
    public bool EstImport { get; set; }
    public string Devise { get; set; } = "DA";
    public int DelaiLivraisonJours { get; set; }
    public string? ConditionsPaiement { get; set; }
    public string? Rc { get; set; }
    public string? Nif { get; set; }
    public string? Nis { get; set; }
    public string? Ai { get; set; }
    public string? Rib { get; set; }
    public decimal SoldeInitial { get; set; }

    /// <summary>Lecture seule : ce que le magasin doit (solde initial pour l'instant ; achats et règlements à l'étape 5).</summary>
    public decimal Solde { get; set; }
    public string? Notes { get; set; }
    public bool Actif { get; set; } = true;
    public DateTime? CreeLeUtc { get; set; }
    public DateTime? ModifieLeUtc { get; set; }
}

/// <summary>Fournisseurs (docs/03 M3) et articles qu'ils fournissent. Droit « tiers.gerer » ; solde initial : « tiers.conditions ».</summary>
public sealed class FournisseurService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de créer ou modifier les fournisseurs.";
    public const string PrefixeCode = ""; // codes automatiques : 1, 2, 3…

    public async Task<IReadOnlyList<FournisseurResume>> RechercherAsync(FiltreFournisseurs filtre)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Fournisseurs.AsNoTracking();
        if (!filtre.InclureInactifs) requete = requete.Where(f => f.Actif);
        if (filtre.ImportSeulement) requete = requete.Where(f => f.EstImport);
        if (!string.IsNullOrWhiteSpace(filtre.Texte))
        {
            var mots = Normalisation.Texte(filtre.Texte).Split(' ');
            var parNom = db.Fournisseurs.AsQueryable();
            foreach (var mot in mots) parNom = parNom.Where(f => f.NomRecherche.Contains(mot));
            var idsNom = parNom.Select(f => f.Id);
            var cle = Normalisation.Reference(filtre.Texte);
            var code = ClientService.NormaliserCode(filtre.Texte);
            var chiffres = Normalisation.Chiffres(filtre.Texte);
            var idsAutres = db.Fournisseurs.Where(f =>
                    (code.Length > 0 && f.Code.Contains(code)) ||
                    (chiffres.Length >= 3 && f.TelephonesRecherche.Contains(chiffres)) ||
                    (cle.Length >= 3 && f.Nif != null && f.Nif.Contains(cle)))
                .Select(f => f.Id);
            requete = requete.Where(f => idsNom.Contains(f.Id) || idsAutres.Contains(f.Id));
        }
        var liste = await requete
            .OrderBy(f => f.NomRecherche)
            .Take(filtre.Maximum)
            .Select(f => new FournisseurResume(f.Id, f.Code, f.Nom, f.Telephone, f.Ville, f.Pays, f.EstImport, f.Devise, f.Actif,
                f.SoldeInitial, db.ArticleFournisseurs.Count(af => af.FournisseurId == f.Id)))
            .ToListAsync();
        // Solde réel (étape 5) : réceptions, retours et règlements compris.
        var soldes = await Achats.ComptesFournisseurs.SoldesAsync(db, liste.Select(f => f.Id).ToList());
        return liste.Select(f => f with { Solde = soldes.GetValueOrDefault(f.Id, f.Solde) }).ToList();
    }

    /// <summary>Un fournisseur par son identifiant, prêt pour l'affichage (avec son solde réel).</summary>
    public async Task<FournisseurResume?> LireResumeAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var f = await db.Fournisseurs.AsNoTracking().Where(x => x.Id == id)
            .Select(f => new FournisseurResume(f.Id, f.Code, f.Nom, f.Telephone, f.Ville, f.Pays, f.EstImport, f.Devise, f.Actif,
                f.SoldeInitial, db.ArticleFournisseurs.Count(af => af.FournisseurId == f.Id)))
            .SingleOrDefaultAsync();
        if (f is null) return null;
        return f with { Solde = await Achats.ComptesFournisseurs.SoldeAsync(db, id) };
    }

    public async Task<FournisseurFiche?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var f = await db.Fournisseurs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (f is null) return null;
        var solde = await Achats.ComptesFournisseurs.SoldeAsync(db, f.Id);
        return new FournisseurFiche
        {
            Id = f.Id, Code = f.Code, Nom = f.Nom, Contact = f.Contact, Telephone = f.Telephone, Telephone2 = f.Telephone2,
            Email = f.Email, Adresse = f.Adresse, Ville = f.Ville, Pays = f.Pays, EstImport = f.EstImport, Devise = f.Devise,
            DelaiLivraisonJours = f.DelaiLivraisonJours, ConditionsPaiement = f.ConditionsPaiement, Rc = f.Rc, Nif = f.Nif,
            Nis = f.Nis, Ai = f.Ai, Rib = f.Rib, SoldeInitial = f.SoldeInitial, Solde = solde, Notes = f.Notes,
            Actif = f.Actif, CreeLeUtc = f.CreeLeUtc, ModifieLeUtc = f.ModifieLeUtc,
        };
    }

    public async Task<Resultat<int>> EnregistrerAsync(FournisseurFiche fiche)
    {
        if (!session.Peut(Permissions.TiersGerer)) return Resultat<int>.Echec(Refus);
        if (string.IsNullOrWhiteSpace(fiche.Nom)) return Resultat<int>.Echec("Indiquez le nom du fournisseur.");
        if (fiche.Nom.Trim().Length > 150) return Resultat<int>.Echec("Le nom est trop long (150 caractères au plus).");
        var code = ClientService.NormaliserCode(fiche.Code);
        if (code.Length > 20) return Resultat<int>.Echec("Le code fournisseur est trop long (20 caractères au plus).");
        if (fiche.DelaiLivraisonJours is < 0 or > 365) return Resultat<int>.Echec("Le délai de livraison va de 0 à 365 jours.");
        if (!string.IsNullOrWhiteSpace(fiche.Email) && !fiche.Email.Contains('@')) return Resultat<int>.Echec("L'adresse e-mail n'est pas valide.");
        var devise = string.IsNullOrWhiteSpace(fiche.Devise) ? "DA" : fiche.Devise.Trim().ToUpperInvariant();
        if (devise.Length > 5) return Resultat<int>.Echec("La devise s'écrit en 3 lettres (DA, EUR, USD…).");

        await using var db = await fabrique.CreateDbContextAsync();
        Fournisseur f;
        var estNouveau = fiche.Id is null;
        if (estNouveau)
        {
            f = new Fournisseur { CreeLeUtc = horloge.GetUtcNow().UtcDateTime };
            db.Fournisseurs.Add(f);
        }
        else
        {
            var existant = await db.Fournisseurs.SingleOrDefaultAsync(x => x.Id == fiche.Id);
            if (existant is null) return Resultat<int>.Echec("Fournisseur introuvable.");
            f = existant;
        }
        if (fiche.SoldeInitial != f.SoldeInitial && !session.Peut(Permissions.TiersConditions))
            return Resultat<int>.Echec("Vous n'avez pas le droit de modifier le solde initial.");

        if (code.Length == 0) code = await Codes.ProchainAsync(db, "FRS", PrefixeCode, 1, c => db.Fournisseurs.AnyAsync(x => x.Code == c));
        if (await db.Fournisseurs.AnyAsync(x => x.Code == code && x.Id != f.Id))
            return Resultat<int>.Echec($"Le code fournisseur « {code} » est déjà utilisé.");

        var avant = estNouveau ? null : Instantane(f);
        f.Code = code;
        f.Nom = fiche.Nom.Trim();
        f.NomRecherche = Normalisation.Texte(fiche.Nom);
        f.Contact = Outils.Nettoyer(fiche.Contact);
        f.Telephone = Outils.Nettoyer(fiche.Telephone);
        f.Telephone2 = Outils.Nettoyer(fiche.Telephone2);
        f.TelephonesRecherche = $"{Normalisation.Chiffres(fiche.Telephone)} {Normalisation.Chiffres(fiche.Telephone2)}".Trim();
        f.Email = Outils.Nettoyer(fiche.Email);
        f.Adresse = Outils.Nettoyer(fiche.Adresse);
        f.Ville = Outils.Nettoyer(fiche.Ville);
        f.Pays = Outils.Nettoyer(fiche.Pays) ?? "Algérie";
        f.EstImport = fiche.EstImport;
        f.Devise = devise;
        f.DelaiLivraisonJours = fiche.DelaiLivraisonJours;
        f.ConditionsPaiement = Outils.Nettoyer(fiche.ConditionsPaiement);
        f.Rc = Outils.Nettoyer(fiche.Rc)?.ToUpperInvariant();
        f.Nif = Outils.Nettoyer(fiche.Nif)?.ToUpperInvariant();
        f.Nis = Outils.Nettoyer(fiche.Nis)?.ToUpperInvariant();
        f.Ai = Outils.Nettoyer(fiche.Ai)?.ToUpperInvariant();
        f.Rib = Outils.Nettoyer(fiche.Rib);
        f.SoldeInitial = fiche.SoldeInitial;
        f.Notes = Outils.Nettoyer(fiche.Notes);
        f.Actif = fiche.Actif;
        f.ModifieLeUtc = horloge.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();

        if (estNouveau)
        {
            await audit.EnregistrerAsync(AuditActions.FournisseurCree, "Fournisseur", f.Id.ToString(), $"{f.Code} — {f.Nom}");
            if (f.SoldeInitial != 0)
                await audit.EnregistrerAsync(AuditActions.SoldeInitialModifie, "Fournisseur", f.Id.ToString(), $"{f.Code} : {TiersAudit.Montant(f.SoldeInitial)}");
        }
        else
        {
            await TiersAudit.EnregistrerChangementsAsync(audit, "Fournisseur", f.Id, f.Code, avant!, Instantane(f));
        }
        return Resultat<int>.Succes(f.Id);
    }

    // ---------- Articles fournis ----------

    public Task<IReadOnlyList<ArticleFourni>> ArticlesDuFournisseurAsync(int fournisseurId) =>
        ListerAsync(af => af.FournisseurId == fournisseurId);

    public Task<IReadOnlyList<ArticleFourni>> FournisseursDeLArticleAsync(int articleId) =>
        ListerAsync(af => af.ArticleId == articleId);

    /// <summary>
    /// Ajoute ou met à jour un article chez un fournisseur. « Préféré » retire ce titre aux autres fournisseurs de l'article.
    /// Le prix n'est enregistré que par qui a le droit de voir les prix d'achat.
    /// </summary>
    public async Task<Resultat> EnregistrerArticleAsync(
        int fournisseurId, int articleId, string? referenceFournisseur, decimal? dernierPrix, int? delaiJours, bool prefere)
    {
        if (!session.Peut(Permissions.TiersGerer)) return Resultat.Echec(Refus);
        if (dernierPrix < 0) return Resultat.Echec("Le prix ne peut pas être négatif.");
        if (delaiJours is < 0 or > 365) return Resultat.Echec("Le délai va de 0 à 365 jours.");
        if (referenceFournisseur?.Trim().Length > 60) return Resultat.Echec("La référence est trop longue (60 caractères au plus).");

        await using var db = await fabrique.CreateDbContextAsync();
        if (!await db.Fournisseurs.AnyAsync(f => f.Id == fournisseurId)) return Resultat.Echec("Fournisseur introuvable.");
        if (!await db.Articles.AnyAsync(a => a.Id == articleId)) return Resultat.Echec("Article introuvable.");

        var lignes = await db.ArticleFournisseurs.Where(af => af.ArticleId == articleId).ToListAsync();
        var ligne = lignes.FirstOrDefault(af => af.FournisseurId == fournisseurId);
        if (ligne is null)
        {
            ligne = new ArticleFournisseur { ArticleId = articleId, FournisseurId = fournisseurId };
            db.ArticleFournisseurs.Add(ligne);
            // Le premier fournisseur d'un article devient son fournisseur préféré.
            if (lignes.Count == 0) prefere = true;
        }
        ligne.ReferenceFournisseur = Outils.Nettoyer(referenceFournisseur);
        ligne.ReferenceNormalisee = Normalisation.Reference(referenceFournisseur);
        if (dernierPrix is { } prix && session.Peut(Permissions.PrixAchatVoir)) ligne.DernierPrix = prix;
        ligne.DelaiJours = delaiJours;
        ligne.Prefere = prefere;
        if (prefere)
            foreach (var autre in lignes.Where(af => af.FournisseurId != fournisseurId)) autre.Prefere = false;
        await db.SaveChangesAsync();
        return Resultat.Succes;
    }

    public async Task<Resultat> RetirerArticleAsync(int fournisseurId, int articleId)
    {
        if (!session.Peut(Permissions.TiersGerer)) return Resultat.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var ligne = await db.ArticleFournisseurs.SingleOrDefaultAsync(af => af.FournisseurId == fournisseurId && af.ArticleId == articleId);
        if (ligne is null) return Resultat.Succes;
        db.ArticleFournisseurs.Remove(ligne);
        await db.SaveChangesAsync();
        return Resultat.Succes;
    }

    private async Task<IReadOnlyList<ArticleFourni>> ListerAsync(System.Linq.Expressions.Expression<Func<ArticleFournisseur, bool>> filtre)
    {
        var voirPrix = session.Peut(Permissions.PrixAchatVoir);
        await using var db = await fabrique.CreateDbContextAsync();
        var lignes = await db.ArticleFournisseurs.AsNoTracking().Where(filtre)
            .Select(af => new ArticleFourni(af.ArticleId, af.Article.Code, af.Article.Designation, af.FournisseurId,
                af.Fournisseur.Code, af.Fournisseur.Nom, af.ReferenceFournisseur, voirPrix ? af.DernierPrix : null, af.DelaiJours, af.Prefere))
            .ToListAsync();
        return lignes.OrderByDescending(l => l.Prefere).ThenBy(l => l.FournisseurNom).ThenBy(l => l.ArticleCode).ToList();
    }

    private static Dictionary<string, string> Instantane(Fournisseur f) => new()
    {
        ["Code"] = f.Code, ["Nom"] = f.Nom, ["Téléphone"] = $"{f.Telephone}|{f.Telephone2}", ["Adresse"] = $"{f.Adresse}|{f.Ville}|{f.Pays}",
        ["Import"] = f.EstImport ? "oui" : "non", ["Devise"] = f.Devise, ["Délai de livraison"] = $"{f.DelaiLivraisonJours} j",
        ["Conditions de paiement"] = f.ConditionsPaiement ?? "", ["Identifiants"] = $"{f.Rc}|{f.Nif}|{f.Nis}|{f.Ai}|{f.Rib}",
        ["Actif"] = f.Actif ? "actif" : "désactivé",
        [TiersAudit.ChampSolde] = TiersAudit.Montant(f.SoldeInitial),
    };
}
