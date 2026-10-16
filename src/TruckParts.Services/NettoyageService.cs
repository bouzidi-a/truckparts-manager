using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;
using TruckParts.Services.Ventes;

namespace TruckParts.Services;

public enum FicheNettoyage
{
    Article,
    Client,
    Fournisseur,
}

public enum GraviteNettoyage
{
    /// <summary>À corriger avant de travailler (une vente ou le stock seraient faux).</summary>
    Bloquant,

    /// <summary>À regarder (doublon probable, prix sous le coût…).</summary>
    Avertissement,

    /// <summary>Utile mais pas urgent (famille, téléphone…).</summary>
    Conseil,
}

/// <param name="Groupe">Lignes d'un même doublon : même groupe (pour les fusionner).</param>
public sealed record PointNettoyage(
    GraviteNettoyage Gravite, FicheNettoyage Fiche, string Controle, int Id, string Code, string Libelle, string Detail, string? Groupe = null)
{
    public string GraviteLibelle => Gravite switch
    {
        GraviteNettoyage.Bloquant => "À corriger",
        GraviteNettoyage.Avertissement => "À vérifier",
        _ => "Conseil",
    };

    public string FicheLibelle => Fiche switch
    {
        FicheNettoyage.Article => "Article",
        FicheNettoyage.Client => "Client",
        _ => "Fournisseur",
    };
}

/// <summary>Chiffres d'ouverture, à comparer avec ceux de l'ancien système avant de l'arrêter.</summary>
public sealed record BilanOuverture(
    int Articles, int ArticlesEnStock, decimal QuantiteEnStock, decimal ValeurStock,
    int Clients, decimal SoldesClients, int ClientsAvecSolde,
    int Fournisseurs, decimal SoldesFournisseurs, int FournisseursAvecSolde);

/// <summary>
/// Mise en service (étape 7) : contrôle des données reprises de l'ancien système (doublons, prix, coûts, stock,
/// coordonnées), chiffres d'ouverture, et fusion d'un doublon qui n'a encore aucune histoire (aucun document).
/// </summary>
public sealed class NettoyageService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    public async Task<IReadOnlyList<PointNettoyage>> ControlerAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var points = new List<PointNettoyage>();

        // ----- Articles -----
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif)
            .Select(a => new
            {
                a.Id, a.Code, a.CodeNormalise, a.Designation, a.DesignationRecherche, a.MarqueFabricantId, a.FamilleId, a.PrixDetail, a.PrixGarage,
                a.PrixRevendeur, a.Pmp, a.PrixAchatDernier, a.StockQte, a.EstKit, Range = a.Emplacements.Any(e => e.Principal),
            })
            .ToListAsync();
        foreach (var g in articles.GroupBy(a => a.CodeNormalise).Where(g => g.Key.Length > 0 && g.Count() > 1))
            foreach (var a in g)
                points.Add(new PointNettoyage(GraviteNettoyage.Avertissement, FicheNettoyage.Article, "Code en double", a.Id, a.Code, a.Designation,
                    $"Même code que {string.Join(", ", g.Where(x => x.Id != a.Id).Select(x => x.Code))} (en ignorant tirets, espaces et points).", $"A:{g.Key}"));
        foreach (var g in articles.GroupBy(a => (a.DesignationRecherche, a.MarqueFabricantId)).Where(g => g.Key.DesignationRecherche.Length > 3 && g.Count() > 1))
        {
            if (g.Select(a => a.CodeNormalise).Distinct().Count() == 1) continue; // déjà signalé par le code
            foreach (var a in g)
                points.Add(new PointNettoyage(GraviteNettoyage.Avertissement, FicheNettoyage.Article, "Désignation en double", a.Id, a.Code, a.Designation,
                    $"Même désignation et même marque que {string.Join(", ", g.Where(x => x.Id != a.Id).Select(x => x.Code))} : doublon probable.", $"D:{g.Key.DesignationRecherche}|{g.Key.MarqueFabricantId}"));
        }
        foreach (var a in articles)
        {
            var cout = a.Pmp > 0 ? a.Pmp : a.PrixAchatDernier;
            if (a.StockQte < 0)
                points.Add(new PointNettoyage(GraviteNettoyage.Bloquant, FicheNettoyage.Article, "Stock négatif", a.Id, a.Code, a.Designation,
                    $"Stock {a.StockQte:0.###} : comptez la pièce (Inventaire) pour repartir d'un stock juste."));
            if (a.PrixDetail <= 0 && !a.EstKit)
                points.Add(new PointNettoyage(GraviteNettoyage.Bloquant, FicheNettoyage.Article, "Sans prix de vente", a.Id, a.Code, a.Designation,
                    "Pas de prix détail : le vendeur devra taper le prix à chaque vente."));
            else if (cout > 0 && a.PrixDetail > 0 && a.PrixDetail < cout)
                points.Add(new PointNettoyage(GraviteNettoyage.Avertissement, FicheNettoyage.Article, "Prix sous le coût", a.Id, a.Code, a.Designation,
                    $"Prix détail {Montants.Texte(a.PrixDetail)} sous le coût {Montants.Texte(cout)}."));
            else if (cout > 0 && ((a.PrixGarage > 0 && a.PrixGarage < cout) || (a.PrixRevendeur > 0 && a.PrixRevendeur < cout)))
                points.Add(new PointNettoyage(GraviteNettoyage.Avertissement, FicheNettoyage.Article, "Prix sous le coût", a.Id, a.Code, a.Designation,
                    $"Prix garage ou revendeur sous le coût {Montants.Texte(cout)}."));
            if (cout <= 0 && a.StockQte > 0 && !a.EstKit)
                points.Add(new PointNettoyage(GraviteNettoyage.Avertissement, FicheNettoyage.Article, "Sans coût d'achat", a.Id, a.Code, a.Designation,
                    "En stock sans prix d'achat : la valeur du stock et la marge seront fausses."));
            if (a.StockQte > 0 && !a.Range)
                points.Add(new PointNettoyage(GraviteNettoyage.Conseil, FicheNettoyage.Article, "Sans emplacement", a.Id, a.Code, a.Designation,
                    "En stock mais sans emplacement : le vendeur ne saura pas où le prendre."));
            if (a.FamilleId is null)
                points.Add(new PointNettoyage(GraviteNettoyage.Conseil, FicheNettoyage.Article, "Sans famille", a.Id, a.Code, a.Designation,
                    "Sans famille : absent des rapports par famille."));
        }

        // ----- Clients -----
        var clients = await db.Clients.AsNoTracking().Where(c => c.Actif && !c.EstComptoir)
            .Select(c => new { c.Id, c.Code, c.Nom, c.NomRecherche, c.TelephonesRecherche, c.Nif, c.Type, c.Telephone, c.Telephone2 })
            .ToListAsync();
        Doublons(points, FicheNettoyage.Client, clients.Select(c => (c.Id, c.Code, c.Nom, c.NomRecherche, c.TelephonesRecherche, c.Nif)));
        foreach (var c in clients)
        {
            if (c.Type != TypeClient.Particulier && string.IsNullOrWhiteSpace(c.Nif))
                points.Add(new PointNettoyage(GraviteNettoyage.Conseil, FicheNettoyage.Client, "Sans NIF", c.Id, c.Code, c.Nom,
                    "Entreprise sans NIF : il est demandé sur ses factures."));
            if (string.IsNullOrWhiteSpace(c.Telephone) && string.IsNullOrWhiteSpace(c.Telephone2))
                points.Add(new PointNettoyage(GraviteNettoyage.Conseil, FicheNettoyage.Client, "Sans téléphone", c.Id, c.Code, c.Nom,
                    "Aucun téléphone : impossible de le joindre pour une relance."));
        }

        // ----- Fournisseurs -----
        var fournisseurs = await db.Fournisseurs.AsNoTracking().Where(f => f.Actif)
            .Select(f => new { f.Id, f.Code, f.Nom, f.NomRecherche, f.TelephonesRecherche, f.Nif }).ToListAsync();
        Doublons(points, FicheNettoyage.Fournisseur, fournisseurs.Select(f => (f.Id, f.Code, f.Nom, f.NomRecherche, f.TelephonesRecherche, f.Nif)));

        return points.OrderBy(p => p.Gravite).ThenBy(p => p.Fiche).ThenBy(p => p.Controle).ThenBy(p => p.Groupe).ThenBy(p => p.Code).ToList();
    }

    /// <summary>Même nom, même téléphone ou même NIF : doublon probable d'un client ou d'un fournisseur.</summary>
    private static void Doublons(List<PointNettoyage> points, FicheNettoyage fiche, IEnumerable<(int Id, string Code, string Nom, string NomRecherche, string Telephones, string? Nif)> tiers)
    {
        var liste = tiers.ToList();
        var groupes = new List<(string Cle, string Raison, List<(int Id, string Code, string Nom, string NomRecherche, string Telephones, string? Nif)> Lignes)>();
        groupes.AddRange(liste.GroupBy(t => t.NomRecherche).Where(g => g.Key.Length > 2 && g.Count() > 1).Select(g => ($"N:{g.Key}", "même nom", g.ToList())));
        groupes.AddRange(liste.SelectMany(t => t.Telephones.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(n => n.Length >= 8).Distinct().Select(n => (n, t)))
            .GroupBy(x => x.n).Where(g => g.Select(x => x.t.Id).Distinct().Count() > 1).Select(g => ($"T:{g.Key}", $"même téléphone {g.Key}", g.Select(x => x.t).DistinctBy(t => t.Id).ToList())));
        groupes.AddRange(liste.Where(t => !string.IsNullOrWhiteSpace(t.Nif)).GroupBy(t => Normalisation.Chiffres(t.Nif)).Where(g => g.Key.Length >= 8 && g.Count() > 1)
            .Select(g => ($"F:{g.Key}", "même NIF", g.ToList())));

        var deja = new HashSet<string>();
        foreach (var (cle, raison, lignes) in groupes)
        {
            var signature = string.Join(',', lignes.Select(l => l.Id).Order());
            if (!deja.Add(signature)) continue; // le même doublon trouvé par le nom et par le téléphone
            foreach (var t in lignes)
                points.Add(new PointNettoyage(GraviteNettoyage.Avertissement, fiche, "Doublon probable", t.Id, t.Code, t.Nom,
                    $"{char.ToUpper(raison[0])}{raison[1..]} que {string.Join(", ", lignes.Where(x => x.Id != t.Id).Select(x => $"{x.Code} {x.Nom}"))}.", cle));
        }
    }

    public async Task<BilanOuverture> BilanAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif).Select(a => new { a.StockQte, a.Pmp, a.PrixAchatDernier }).ToListAsync();
        var enStock = articles.Where(a => a.StockQte > 0).ToList();
        var clients = await db.Clients.AsNoTracking().Where(c => c.Actif && !c.EstComptoir).Select(c => c.SoldeInitial).ToListAsync();
        var fournisseurs = await db.Fournisseurs.AsNoTracking().Where(f => f.Actif).Select(f => f.SoldeInitial).ToListAsync();
        return new BilanOuverture(articles.Count, enStock.Count, enStock.Sum(a => a.StockQte),
            Math.Round(enStock.Sum(a => a.StockQte * (a.Pmp > 0 ? a.Pmp : a.PrixAchatDernier)), 2),
            clients.Count, clients.Sum(), clients.Count(s => s != 0), fournisseurs.Count, fournisseurs.Sum(), fournisseurs.Count(s => s != 0));
    }

    /// <summary>
    /// Fusionne l'article « doublon » dans « garde » : références, véhicules, fournisseurs, emplacements, favoris et stock
    /// passent sur la fiche gardée (PMP recalculé), l'ancien code devient une référence « ancienne » (on le retrouve en
    /// cherchant), et le doublon est désactivé. Seulement si le doublon n'a encore aucune vente, achat, inventaire…
    /// </summary>
    public async Task<Resultat> FusionnerArticlesAsync(int gardeId, int doublonId)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec("Vous n'avez pas le droit de modifier les articles.");
        if (gardeId == doublonId) return Resultat.Echec("Choisissez deux articles différents.");
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var garde = await db.Articles.Include(a => a.References).Include(a => a.Compatibilites).SingleOrDefaultAsync(a => a.Id == gardeId && a.Actif);
        var doublon = await db.Articles.Include(a => a.References).Include(a => a.Compatibilites).SingleOrDefaultAsync(a => a.Id == doublonId && a.Actif);
        if (garde is null || doublon is null) return Resultat.Echec("Article introuvable (ou déjà désactivé).");

        var histoire = new List<string>();
        if (await db.LignesDocuments.AnyAsync(l => l.ArticleId == doublonId)) histoire.Add("ventes");
        if (await db.LignesAchats.AnyAsync(l => l.ArticleId == doublonId)) histoire.Add("achats");
        if (await db.LignesInventaires.AnyAsync(l => l.ArticleId == doublonId)) histoire.Add("inventaires");
        if (await db.Consignes.AnyAsync(c => c.ArticleId == doublonId)) histoire.Add("consignes");
        if (await db.CertificatsGarantie.AnyAsync(c => c.ArticleId == doublonId)) histoire.Add("garanties");
        if (await db.LignesTransfert.AnyAsync(l => l.ArticleId == doublonId)) histoire.Add("transferts");
        if (await db.MouvementsStock.AnyAsync(m => m.ArticleId == doublonId && m.Type != TypeMouvement.StockInitial)) histoire.Add("mouvements de stock");
        if (await db.KitComposants.AnyAsync(k => k.KitId == doublonId || k.ComposantId == doublonId)) histoire.Add("kit");
        if (histoire.Count > 0)
            return Resultat.Echec($"{doublon.Code} a déjà une histoire ({string.Join(", ", histoire)}) : désactivez-le plutôt (la fusion ne sert qu'aux doublons de la reprise).");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        foreach (var r in doublon.References.ToList())
        {
            doublon.References.Remove(r);
            if (!garde.References.Any(x => x.Type == r.Type && x.NumeroNormalise == r.NumeroNormalise))
                garde.References.Add(new ArticleReference { Type = r.Type, Marque = r.Marque, Numero = r.Numero, NumeroNormalise = r.NumeroNormalise });
        }
        if (doublon.CodeNormalise != garde.CodeNormalise && !garde.References.Any(x => x.NumeroNormalise == doublon.CodeNormalise))
            garde.References.Add(new ArticleReference { Type = TypeReference.Ancienne, Numero = doublon.Code, NumeroNormalise = doublon.CodeNormalise });
        foreach (var c in doublon.Compatibilites.ToList())
        {
            doublon.Compatibilites.Remove(c);
            if (!garde.Compatibilites.Any(x => x.ModeleVehiculeId == c.ModeleVehiculeId))
                garde.Compatibilites.Add(new ArticleCompatibilite { ModeleVehiculeId = c.ModeleVehiculeId, AnneeDebut = c.AnneeDebut, AnneeFin = c.AnneeFin, Note = c.Note });
        }
        foreach (var f in await db.ArticleFournisseurs.Where(f => f.ArticleId == doublonId).ToListAsync())
        {
            db.ArticleFournisseurs.Remove(f);
            if (!await db.ArticleFournisseurs.AnyAsync(x => x.ArticleId == gardeId && x.FournisseurId == f.FournisseurId))
                db.ArticleFournisseurs.Add(new ArticleFournisseur
                {
                    ArticleId = gardeId, FournisseurId = f.FournisseurId, ReferenceFournisseur = f.ReferenceFournisseur, ReferenceNormalisee = f.ReferenceNormalisee,
                    DernierPrix = f.DernierPrix, DelaiJours = f.DelaiJours,
                });
        }
        foreach (var fav in await db.ClientFavoris.Where(f => f.ArticleId == doublonId).ToListAsync())
        {
            db.ClientFavoris.Remove(fav);
            if (!await db.ClientFavoris.AnyAsync(x => x.ArticleId == gardeId && x.ClientId == fav.ClientId))
                db.ClientFavoris.Add(new ClientFavori { ClientId = fav.ClientId, ArticleId = gardeId });
        }

        // Emplacements et stock : ce qui était rangé pour le doublon l'est maintenant pour l'article gardé.
        var liensGarde = await db.ArticleEmplacements.Where(l => l.ArticleId == gardeId).ToListAsync();
        foreach (var l in await db.ArticleEmplacements.Where(l => l.ArticleId == doublonId).ToListAsync())
        {
            db.ArticleEmplacements.Remove(l);
            var existant = liensGarde.FirstOrDefault(x => x.EmplacementId == l.EmplacementId);
            if (existant is not null) existant.Quantite += l.Quantite;
            else
            {
                var nouveau = new ArticleEmplacement { ArticleId = gardeId, EmplacementId = l.EmplacementId, Quantite = l.Quantite, Principal = l.Principal && !liensGarde.Any(x => x.Principal) };
                db.ArticleEmplacements.Add(nouveau);
                liensGarde.Add(nouveau);
            }
        }
        var coutDoublon = doublon.Pmp > 0 ? doublon.Pmp : doublon.PrixAchatDernier;
        if (doublon.StockQte != 0)
        {
            garde.Pmp = StockService.NouveauPmp(garde.StockQte, garde.Pmp, doublon.StockQte, coutDoublon);
            garde.StockQte += doublon.StockQte;
        }
        foreach (var m in await db.MouvementsStock.Where(m => m.ArticleId == doublonId).ToListAsync())
        {
            m.ArticleId = gardeId;
            m.Motif = $"{m.Motif} (repris de {doublon.Code})".Trim();
        }
        if (garde.PrixDetail <= 0) garde.PrixDetail = doublon.PrixDetail;
        if (garde.PrixGarage <= 0) garde.PrixGarage = doublon.PrixGarage;
        if (garde.PrixRevendeur <= 0) garde.PrixRevendeur = doublon.PrixRevendeur;
        if (garde.PrixAchatDernier <= 0) garde.PrixAchatDernier = doublon.PrixAchatDernier;
        garde.FamilleId ??= doublon.FamilleId;
        garde.MarqueFabricantId ??= doublon.MarqueFabricantId;
        garde.ModifieLeUtc = maintenant;

        var stockDoublon = doublon.StockQte;
        doublon.StockQte = 0;
        doublon.Actif = false;
        doublon.Notes = $"{doublon.Notes}\nFusionné dans {garde.Code} le {maintenant:dd/MM/yyyy}.".Trim();
        doublon.ModifieLeUtc = maintenant;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.FusionFiches, "Article", gardeId.ToString(),
            $"{doublon.Code} fusionné dans {garde.Code} (stock repris : {stockDoublon:0.###})");
        return Resultat.Succes;
    }

    /// <summary>Fusionne un client en double (sans aucun document ni règlement) : camions, favoris et solde d'ouverture passent sur la fiche gardée.</summary>
    public async Task<Resultat> FusionnerClientsAsync(int gardeId, int doublonId)
    {
        if (!session.Peut(Permissions.TiersGerer)) return Resultat.Echec("Vous n'avez pas le droit de modifier les clients.");
        if (gardeId == doublonId) return Resultat.Echec("Choisissez deux clients différents.");
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var garde = await db.Clients.SingleOrDefaultAsync(c => c.Id == gardeId && c.Actif && !c.EstComptoir);
        var doublon = await db.Clients.SingleOrDefaultAsync(c => c.Id == doublonId && c.Actif && !c.EstComptoir);
        if (garde is null || doublon is null) return Resultat.Echec("Client introuvable (ou déjà désactivé).");
        if (await db.Documents.AnyAsync(d => d.ClientId == doublonId) || await db.Reglements.AnyAsync(r => r.ClientId == doublonId)
            || await db.Consignes.AnyAsync(c => c.ClientId == doublonId) || await db.CertificatsGarantie.AnyAsync(c => c.ClientId == doublonId)
            || await db.RelancesClients.AnyAsync(r => r.ClientId == doublonId))
            return Resultat.Echec($"{doublon.Nom} a déjà des documents ou des règlements : désactivez-le plutôt.");

        foreach (var v in await db.VehiculesClients.Where(v => v.ClientId == doublonId).ToListAsync()) v.ClientId = gardeId;
        foreach (var fav in await db.ClientFavoris.Where(f => f.ClientId == doublonId).ToListAsync())
        {
            db.ClientFavoris.Remove(fav);
            if (!await db.ClientFavoris.AnyAsync(x => x.ClientId == gardeId && x.ArticleId == fav.ArticleId))
                db.ClientFavoris.Add(new ClientFavori { ClientId = gardeId, ArticleId = fav.ArticleId });
        }
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        garde.SoldeInitial += doublon.SoldeInitial;
        garde.Telephone ??= doublon.Telephone;
        garde.Telephone2 ??= doublon.Telephone2 is { } t2 && t2 != garde.Telephone ? t2 : null;
        if (garde.Telephone2 is null && doublon.Telephone is { } t && t != garde.Telephone) garde.Telephone2 = t;
        garde.TelephonesRecherche = $"{Normalisation.Chiffres(garde.Telephone)} {Normalisation.Chiffres(garde.Telephone2)}".Trim();
        garde.Nif ??= doublon.Nif;
        garde.Rc ??= doublon.Rc;
        garde.Nis ??= doublon.Nis;
        garde.Ai ??= doublon.Ai;
        garde.Adresse ??= doublon.Adresse;
        garde.ModifieLeUtc = maintenant;
        var solde = doublon.SoldeInitial;
        doublon.SoldeInitial = 0;
        doublon.Actif = false;
        doublon.Notes = $"{doublon.Notes}\nFusionné dans {garde.Code} le {maintenant:dd/MM/yyyy}.".Trim();
        doublon.ModifieLeUtc = maintenant;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.FusionFiches, "Client", gardeId.ToString(),
            $"{doublon.Code} {doublon.Nom} fusionné dans {garde.Code} (solde d'ouverture repris : {Montants.Texte(solde)})");
        return Resultat.Succes;
    }

    /// <summary>Fusionne un fournisseur en double (sans achat ni règlement) : articles fournis et solde d'ouverture passent sur la fiche gardée.</summary>
    public async Task<Resultat> FusionnerFournisseursAsync(int gardeId, int doublonId)
    {
        if (!session.Peut(Permissions.TiersGerer)) return Resultat.Echec("Vous n'avez pas le droit de modifier les fournisseurs.");
        if (gardeId == doublonId) return Resultat.Echec("Choisissez deux fournisseurs différents.");
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var garde = await db.Fournisseurs.SingleOrDefaultAsync(f => f.Id == gardeId && f.Actif);
        var doublon = await db.Fournisseurs.SingleOrDefaultAsync(f => f.Id == doublonId && f.Actif);
        if (garde is null || doublon is null) return Resultat.Echec("Fournisseur introuvable (ou déjà désactivé).");
        if (await db.DocumentsAchats.AnyAsync(d => d.FournisseurId == doublonId) || await db.ReglementsFournisseurs.AnyAsync(r => r.FournisseurId == doublonId))
            return Resultat.Echec($"{doublon.Nom} a déjà des achats ou des règlements : désactivez-le plutôt.");

        foreach (var f in await db.ArticleFournisseurs.Where(f => f.FournisseurId == doublonId).ToListAsync())
        {
            db.ArticleFournisseurs.Remove(f);
            if (!await db.ArticleFournisseurs.AnyAsync(x => x.FournisseurId == gardeId && x.ArticleId == f.ArticleId))
                db.ArticleFournisseurs.Add(new ArticleFournisseur
                {
                    ArticleId = f.ArticleId, FournisseurId = gardeId, ReferenceFournisseur = f.ReferenceFournisseur, ReferenceNormalisee = f.ReferenceNormalisee,
                    DernierPrix = f.DernierPrix, DelaiJours = f.DelaiJours,
                });
        }
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        garde.SoldeInitial += doublon.SoldeInitial;
        garde.Telephone ??= doublon.Telephone;
        garde.TelephonesRecherche = $"{Normalisation.Chiffres(garde.Telephone)} {Normalisation.Chiffres(garde.Telephone2)}".Trim();
        garde.Nif ??= doublon.Nif;
        garde.Rib ??= doublon.Rib;
        garde.ModifieLeUtc = maintenant;
        var solde = doublon.SoldeInitial;
        doublon.SoldeInitial = 0;
        doublon.Actif = false;
        doublon.Notes = $"{doublon.Notes}\nFusionné dans {garde.Code} le {maintenant:dd/MM/yyyy}.".Trim();
        doublon.ModifieLeUtc = maintenant;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.FusionFiches, "Fournisseur", gardeId.ToString(),
            $"{doublon.Code} {doublon.Nom} fusionné dans {garde.Code} (solde d'ouverture repris : {Montants.Texte(solde)})");
        return Resultat.Succes;
    }
}
