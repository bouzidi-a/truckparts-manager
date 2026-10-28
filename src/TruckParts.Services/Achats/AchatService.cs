using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;

namespace TruckParts.Services.Achats;

/// <summary>
/// Une ligne saisie. Prix vide : dernier prix chez ce fournisseur (sinon dernier prix d'achat ; PMP pour une sortie).
/// <paramref name="LigneCommandeId"/> : ligne de commande livrée (réception) ; <paramref name="MouvementeStock"/> faux :
/// ancienne pièce renvoyée (consigne) qui n'est pas dans le stock.
/// </summary>
public sealed record LigneAchatSaisie(
    int? ArticleId, decimal Quantite, decimal? PrixUnitaire = null, decimal RemisePct = 0, string? Designation = null,
    string? ReferenceFournisseur = null, string? Emplacement = null, int? LigneCommandeId = null, bool MouvementeStock = true,
    decimal? PoidsUnitaireKg = null);

public sealed record FraisSaisie(TypeFrais Type, decimal Montant, RepartitionFrais Repartition = RepartitionFrais.Valeur, string? Libelle = null, bool PayeAuFournisseur = false);

public sealed class AchatSaisie
{
    /// <summary>Brouillon à reprendre ; vide pour un nouveau document.</summary>
    public int? Id { get; set; }
    public TypeAchat Type { get; set; } = TypeAchat.Commande;
    public int? FournisseurId { get; set; }
    public string? ReferenceFournisseur { get; set; }

    /// <summary>Réception d'une commande.</summary>
    public int? CommandeId { get; set; }
    public DateTime? DateEcheanceUtc { get; set; }
    public DateTime? DateLivraisonPrevueUtc { get; set; }
    public string Devise { get; set; } = "DA";
    public decimal TauxChange { get; set; } = 1;
    public List<LigneAchatSaisie> Lignes { get; set; } = [];
    public List<FraisSaisie> Frais { get; set; } = [];

    /// <summary>Facture fournisseur : les réceptions qu'elle reprend (vide = facture directe, sans réception).</summary>
    public List<int> Receptions { get; set; } = [];

    /// <summary>Facture fournisseur : le montant écrit sur la facture reçue.</summary>
    public decimal? MontantFacture { get; set; }
    public string? Motif { get; set; }
    public string? Note { get; set; }
}

/// <summary>Ce qu'il faut savoir d'un article pour l'ajouter à un achat.</summary>
public sealed record LigneAchatProposee(
    int ArticleId, string Code, string Designation, string? ReferenceFournisseur, decimal Prix, string? Emplacement,
    decimal Stock, decimal Pmp, decimal? PoidsKg, bool Actif);

public sealed record AchatResume(
    int Id, TypeAchat Type, StatutAchat Statut, string? Numero, DateTime? DateUtc, DateTime CreeLeUtc, int? FournisseurId,
    string FournisseurNom, string? ReferenceFournisseur, decimal Montant, decimal Paye, int SensSolde, string? FactureNumero,
    string NomUtilisateur, EtatCommande? Etat, string? Motif)
{
    public string TypeLibelle => TypesAchat.Libelle(Type);
    public string StatutLibelle => Etat is { } e ? Libelle(e) : TypesAchat.Statut(Statut);
    public decimal Reste => SensSolde == 0 ? 0 : Montant - Math.Abs(Paye);

    public static string Libelle(EtatCommande e) => e switch
    {
        EtatCommande.EnAttente => "En attente de livraison",
        EtatCommande.Partielle => "Reçue en partie",
        EtatCommande.Recue => "Reçue",
        EtatCommande.Cloturee => "Clôturée",
        _ => e.ToString(),
    };
}

public enum EtatCommande
{
    EnAttente,
    Partielle,
    Recue,
    Cloturee,
}

public sealed record FiltreAchats(
    TypeAchat? Type = null, int? FournisseurId = null, DateTime? DuUtc = null, DateTime? AuUtc = null, string? Texte = null,
    bool NonPayesSeulement = false, bool NonFacturesSeulement = false, bool CommandesOuvertes = false, StatutAchat? Statut = null, int Maximum = 500);

public sealed record LigneAchatDetail(
    int Id, int? ArticleId, string Code, string Designation, string? ReferenceFournisseur, decimal Quantite, decimal PrixUnitaire,
    decimal RemisePct, decimal Total, decimal Frais, decimal CoutUnitaire, string? Emplacement, int? LigneCommandeId,
    bool MouvementeStock, decimal QuantiteRecue, decimal QuantiteCommandee);

public sealed record FraisDetail(TypeFrais Type, string? Libelle, decimal Montant, RepartitionFrais Repartition, bool PayeAuFournisseur)
{
    public string TypeLibelle => string.IsNullOrWhiteSpace(Libelle) ? TypesAchat.Frais(Type) : Libelle!;
}

/// <summary>Tout un document d'achat, pour l'afficher ou l'imprimer.</summary>
public sealed record AchatDetail(
    int Id, TypeAchat Type, StatutAchat Statut, string? Numero, DateTime? DateUtc, int? FournisseurId, string FournisseurNom,
    string? FournisseurAdresse, string? FournisseurIdentifiants, string? FournisseurCode, string? ReferenceFournisseur,
    string? CommandeNumero, string? FactureNumero, IReadOnlyList<string> NumerosLies, DateTime? DateEcheanceUtc,
    DateTime? DateLivraisonPrevueUtc, string Devise, decimal TauxChange, decimal TotalMarchandise, decimal TotalFrais,
    decimal FraisFournisseur, decimal Montant, int SensSolde, decimal? MontantFacture, decimal Paye, string? Motif, string? Note,
    string NomUtilisateur, bool Cloturee, EtatCommande? Etat, IReadOnlyList<LigneAchatDetail> Lignes, IReadOnlyList<FraisDetail> Frais,
    int NombreImpressions, int? ModeleVersionId)
{
    public string TypeLibelle => TypesAchat.Libelle(Type);
    public decimal Reste => SensSolde == 0 ? 0 : Montant - Math.Abs(Paye);

    /// <summary>Facture fournisseur : différence entre la facture reçue et les réceptions reprises.</summary>
    public decimal? Ecart => MontantFacture is { } m && Type == TypeAchat.Facture ? m - Montant : null;
}

/// <summary>Article à commander (docs/03 M1 — réapprovisionnement) : sous le stock minimum, déjà commandé déduit.</summary>
public sealed record SuggestionAchat(
    int ArticleId, string Code, string Designation, decimal Stock, decimal StockMin, decimal StockMax, decimal EnCommande,
    decimal QuantiteSuggeree, int? FournisseurId, string? FournisseurNom, string? ReferenceFournisseur, decimal DernierPrix);

/// <summary>
/// Achats (docs/03 M7, docs/08 §3.17–3.21) : commandes fournisseurs, réceptions (partielles, frais d'approche, coût de
/// revient et PMP, emplacement de rangement), factures fournisseurs, retours fournisseurs, bons de sortie et
/// réapprovisionnement. Chaque validation se fait dans une seule transaction et prend son numéro à ce moment.
/// </summary>
public sealed class AchatService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de gérer les achats.";
    private const string RefusSortie = "Vous n'avez pas le droit de faire un bon de sortie.";

    private bool PeutFaire(TypeAchat type) => session.Peut(type == TypeAchat.Sortie ? Permissions.StockSortie : Permissions.AchatsGerer);

    // ---------- Saisie ----------

    public async Task<LigneAchatProposee?> PreparerLigneAsync(int articleId, int? fournisseurId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var a = await db.Articles.AsNoTracking().Include(x => x.Emplacements).ThenInclude(e => e.Emplacement)
            .SingleOrDefaultAsync(x => x.Id == articleId);
        if (a is null) return null;
        var af = fournisseurId is { } f
            ? await db.ArticleFournisseurs.AsNoTracking().SingleOrDefaultAsync(x => x.ArticleId == articleId && x.FournisseurId == f)
            : null;
        var prix = af?.DernierPrix > 0 ? af.DernierPrix : a.PrixAchatDernier > 0 ? a.PrixAchatDernier : a.Pmp;
        return new LigneAchatProposee(a.Id, a.Code, a.Designation, af?.ReferenceFournisseur, prix,
            a.Emplacements.FirstOrDefault(e => e.Principal)?.Emplacement.Code, a.StockQte, a.Pmp, a.PoidsKg, a.Actif);
    }

    /// <summary>Retrouve un article par la référence du fournisseur (ce qu'il écrit sur son BL).</summary>
    public async Task<int?> ArticleParReferenceFournisseurAsync(int fournisseurId, string reference)
    {
        var cle = Normalisation.Reference(reference);
        if (cle.Length == 0) return null;
        await using var db = await fabrique.CreateDbContextAsync();
        return await db.ArticleFournisseurs.AsNoTracking().Where(x => x.FournisseurId == fournisseurId && x.ReferenceNormalisee == cle)
            .Select(x => (int?)x.ArticleId).FirstOrDefaultAsync();
    }

    public async Task<Resultat<int>> EnregistrerBrouillonAsync(AchatSaisie saisie)
    {
        if (!PeutFaire(saisie.Type)) return Resultat<int>.Echec(saisie.Type == TypeAchat.Sortie ? RefusSortie : Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var p = await PreparerAsync(db, saisie);
        if (!p.Ok) return Resultat<int>.Echec(p.Erreur!);
        await db.SaveChangesAsync();
        return Resultat<int>.Succes(p.Valeur!.Id);
    }

    public async Task<AchatSaisie?> ReprendreAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.DocumentsAchats.AsNoTracking().Include(x => x.Lignes).Include(x => x.Frais).AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id);
        if (d is null || d.Statut != StatutAchat.Brouillon) return null;
        return new AchatSaisie
        {
            Id = d.Id, Type = d.Type, FournisseurId = d.FournisseurId, ReferenceFournisseur = d.ReferenceFournisseur, CommandeId = d.CommandeId,
            DateEcheanceUtc = d.DateEcheanceUtc, DateLivraisonPrevueUtc = d.DateLivraisonPrevueUtc, Devise = d.Devise, TauxChange = d.TauxChange,
            MontantFacture = d.MontantFacture, Motif = d.Motif, Note = d.Note,
            Lignes = d.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneAchatSaisie(l.ArticleId, l.Quantite, l.PrixUnitaire, l.RemisePct, l.Designation,
                l.ReferenceFournisseur, l.Emplacement, l.LigneCommandeId, l.MouvementeStock, l.PoidsUnitaireKg)).ToList(),
            Frais = d.Frais.Select(f => new FraisSaisie(f.Type, f.Montant, f.Repartition, f.Libelle, f.PayeAuFournisseur)).ToList(),
        };
    }

    public async Task<Resultat> SupprimerBrouillonAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.DocumentsAchats.SingleOrDefaultAsync(x => x.Id == id);
        if (d is null) return Resultat.Succes;
        if (!PeutFaire(d.Type)) return Resultat.Echec(Refus);
        if (d.Statut != StatutAchat.Brouillon) return Resultat.Echec("Un document validé ne se supprime pas.");
        db.DocumentsAchats.Remove(d);
        await db.SaveChangesAsync();
        return Resultat.Succes;
    }

    /// <summary>Réception d'une commande : les lignes avec ce qui reste à recevoir, au prix commandé.</summary>
    public async Task<Resultat<AchatSaisie>> ReceptionDepuisCommandeAsync(int commandeId)
    {
        var c = await LireAsync(commandeId);
        if (c is null || c.Type != TypeAchat.Commande || c.Statut != StatutAchat.Valide) return Resultat<AchatSaisie>.Echec("Commande introuvable ou non validée.");
        if (c.Cloturee) return Resultat<AchatSaisie>.Echec("Cette commande est clôturée.");
        var lignes = c.Lignes.Where(l => l.Quantite - l.QuantiteRecue > 0)
            .Select(l => new LigneAchatSaisie(l.ArticleId, l.Quantite - l.QuantiteRecue, l.PrixUnitaire, l.RemisePct, l.Designation,
                l.ReferenceFournisseur, l.Emplacement, l.Id))
            .ToList();
        if (lignes.Count == 0) return Resultat<AchatSaisie>.Echec("Tout a déjà été reçu sur cette commande.");
        return Resultat<AchatSaisie>.Succes(new AchatSaisie
        {
            Type = TypeAchat.Reception, FournisseurId = c.FournisseurId, CommandeId = c.Id, Devise = c.Devise, TauxChange = c.TauxChange, Lignes = lignes,
        });
    }

    // ---------- Validation ----------

    public async Task<Resultat<int>> ValiderAsync(AchatSaisie saisie)
    {
        if (!PeutFaire(saisie.Type)) return Resultat<int>.Echec(saisie.Type == TypeAchat.Sortie ? RefusSortie : Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var p = await PreparerAsync(db, saisie);
        if (!p.Ok) return Resultat<int>.Echec(p.Erreur!);
        var d = p.Valeur!;
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        if (d.Lignes.Count == 0 && !(d.Type == TypeAchat.Facture && saisie.Receptions.Count > 0))
            return Resultat<int>.Echec("Ajoutez au moins une ligne.");

        d.Statut = StatutAchat.Valide;
        d.DateUtc = maintenant;
        d.Numero = await NumerotationService.PrendreAsync(db, TypesAchat.Prefixe(d.Type), maintenant.Year);
        var details = "";

        switch (d.Type)
        {
            case TypeAchat.Commande:
                d.SensSolde = 0;
                break;

            case TypeAchat.Reception:
                if (await VerifierCommandeAsync(db, d) is { } refusCommande) return Resultat<int>.Echec(refusCommande);
                if (await EntrerEnStockAsync(db, d, maintenant) is { } refusEntree) return Resultat<int>.Echec(refusEntree);
                break;

            case TypeAchat.Facture when saisie.Receptions.Count > 0:
            {
                var ids = saisie.Receptions.Distinct().ToList();
                var receptions = await db.DocumentsAchats.Include(x => x.Lignes).Where(x => ids.Contains(x.Id)).ToListAsync();
                if (receptions.Count != ids.Count || receptions.Any(r => r.Type != TypeAchat.Reception || r.Statut != StatutAchat.Valide))
                    return Resultat<int>.Echec("Une des réceptions choisies n'existe pas ou n'est pas validée.");
                if (receptions.Any(r => r.FournisseurId != d.FournisseurId)) return Resultat<int>.Echec("Les réceptions doivent être de ce fournisseur.");
                if (receptions.FirstOrDefault(r => r.FactureId is not null) is { } dejaFacturee)
                    return Resultat<int>.Echec($"La réception {dejaFacturee.Numero} est déjà sur une facture.");
                // Les réceptions ont déjà fait le stock et la dette : la facture les reprend sans les doubler.
                d.SensSolde = 0;
                d.MouvementeStock = false;
                d.Lignes.Clear();
                var ordre = 0;
                foreach (var l in receptions.OrderBy(r => r.DateUtc).SelectMany(r => r.Lignes.OrderBy(x => x.Ordre)))
                {
                    d.Lignes.Add(new LigneAchat
                    {
                        Ordre = ++ordre, ArticleId = l.ArticleId, Code = l.Code, Designation = l.Designation, ReferenceFournisseur = l.ReferenceFournisseur,
                        Quantite = l.Quantite, PrixUnitaire = l.PrixUnitaire, RemisePct = l.RemisePct, Total = l.Total, Frais = l.Frais,
                        CoutUnitaire = l.CoutUnitaire, MouvementeStock = false,
                    });
                }
                d.TotalMarchandise = receptions.Sum(r => r.TotalMarchandise);
                d.TotalFrais = receptions.Sum(r => r.TotalFrais);
                d.FraisFournisseur = receptions.Sum(r => r.FraisFournisseur);
                d.Montant = receptions.Sum(r => r.Montant);
                d.Frais.Clear();
                await db.SaveChangesAsync();
                foreach (var r in receptions) r.FactureId = d.Id;
                details = $"réceptions {string.Join(", ", receptions.Select(r => r.Numero))}";
                if (d.MontantFacture is { } m && m != d.Montant) details += $", écart avec la facture reçue {Montants(m - d.Montant)}";
                break;
            }

            case TypeAchat.Facture:
                // Facture directe (sans bon de réception) : elle fait l'entrée en stock et la dette.
                if (await EntrerEnStockAsync(db, d, maintenant) is { } refusFacture) return Resultat<int>.Echec(refusFacture);
                break;

            case TypeAchat.Retour:
            {
                foreach (var l in d.Lignes.Where(l => l.MouvementeStock && l.ArticleId is not null))
                {
                    var article = await db.Articles.SingleAsync(a => a.Id == l.ArticleId);
                    if (article.StockQte < l.Quantite)
                        return Resultat<int>.Echec($"Stock insuffisant pour {article.Code} : {article.StockQte:0.###} en stock, {l.Quantite:0.###} à retourner.");
                    StockService.Appliquer(db, article, -l.Quantite, TypeMouvement.RetourFournisseur, 0, d.Motif, d.Numero, session, maintenant);
                    d.MouvementeStock = true;
                }
                d.SensSolde = -1;
                break;
            }

            case TypeAchat.Sortie:
            {
                if (string.IsNullOrWhiteSpace(d.Motif)) return Resultat<int>.Echec("Indiquez le motif de la sortie (casse, perte, usage interne…).");
                var type = d.Motif.StartsWith("Casse", StringComparison.OrdinalIgnoreCase) ? TypeMouvement.Casse : TypeMouvement.Sortie;
                foreach (var l in d.Lignes)
                {
                    if (l.ArticleId is null) return Resultat<int>.Echec("Un bon de sortie ne contient que des articles du stock.");
                    var article = await db.Articles.SingleAsync(a => a.Id == l.ArticleId);
                    if (article.StockQte < l.Quantite)
                        return Resultat<int>.Echec($"Stock insuffisant pour {article.Code} : {article.StockQte:0.###} en stock.");
                    // Une sortie se valorise au PMP (c'est une perte pour le magasin, pas un prix).
                    l.PrixUnitaire = l.CoutUnitaire = article.Pmp;
                    l.Total = Arrondi(l.Quantite * article.Pmp);
                    StockService.Appliquer(db, article, -l.Quantite, type, 0, d.Motif, d.Numero, session, maintenant);
                }
                d.TotalMarchandise = d.Montant = d.Lignes.Sum(l => l.Total);
                d.SensSolde = 0;
                d.MouvementeStock = true;
                details = $"{d.Motif} — valeur {Montants(d.Montant)}";
                break;
            }
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        var action = d.Type == TypeAchat.Sortie ? AuditActions.BonSortie : AuditActions.AchatValide;
        await audit.EnregistrerAsync(action, "DocumentAchat", d.Id.ToString(),
            $"{d.Numero} {d.FournisseurNom} {Montants(d.Montant)}".Trim() + (details.Length > 0 ? $" ({details})" : ""));
        return Resultat<int>.Succes(d.Id);
    }

    /// <summary>Clôture une commande : ce qui n'est pas arrivé n'est plus attendu (et ne sera plus proposé).</summary>
    public async Task<Resultat> CloturerCommandeAsync(int commandeId)
    {
        if (!session.Peut(Permissions.AchatsGerer)) return Resultat.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var c = await db.DocumentsAchats.SingleOrDefaultAsync(x => x.Id == commandeId);
        if (c is null || c.Type != TypeAchat.Commande || c.Statut != StatutAchat.Valide) return Resultat.Echec("Commande introuvable ou non validée.");
        if (c.Cloturee) return Resultat.Succes;
        var receptions = await db.DocumentsAchats.AnyAsync(r => r.CommandeId == c.Id && r.Statut == StatutAchat.Valide);
        if (!receptions) c.Statut = StatutAchat.Annule;
        c.Cloturee = true;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.CommandeCloturee, "DocumentAchat", c.Id.ToString(), $"{c.Numero} {(receptions ? "clôturée" : "annulée (rien reçu)")}");
        return Resultat.Succes;
    }

    // ---------- Lecture ----------

    public async Task<IReadOnlyList<AchatResume>> ListerAsync(FiltreAchats filtre)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.DocumentsAchats.AsNoTracking().AsQueryable();
        if (filtre.Type is { } t) requete = requete.Where(d => d.Type == t);
        if (filtre.FournisseurId is { } f) requete = requete.Where(d => d.FournisseurId == f);
        if (filtre.Statut is { } s) requete = requete.Where(d => d.Statut == s);
        else requete = requete.Where(d => d.Statut != StatutAchat.Brouillon || d.NomUtilisateur == session.NomUtilisateur);
        if (filtre.DuUtc is { } du) requete = requete.Where(d => (d.DateUtc ?? d.CreeLeUtc) >= du);
        if (filtre.AuUtc is { } au) requete = requete.Where(d => (d.DateUtc ?? d.CreeLeUtc) < au);
        if (filtre.NonFacturesSeulement) requete = requete.Where(d => d.FactureId == null && d.Statut == StatutAchat.Valide);
        if (filtre.CommandesOuvertes) requete = requete.Where(d => d.Type == TypeAchat.Commande && d.Statut == StatutAchat.Valide && !d.Cloturee);
        if (!string.IsNullOrWhiteSpace(filtre.Texte))
        {
            var texte = filtre.Texte.Trim();
            requete = requete.Where(d => (d.Numero != null && d.Numero.Contains(texte)) || d.FournisseurNom.Contains(texte)
                || (d.ReferenceFournisseur != null && d.ReferenceFournisseur.Contains(texte)));
        }
        var docs = await requete.OrderByDescending(d => d.DateUtc ?? d.CreeLeUtc).ThenByDescending(d => d.Id).Take(filtre.Maximum).ToListAsync();
        var ids = docs.Select(d => d.Id).ToList();
        var payes = await ComptesFournisseurs.PayesAsync(db, ids);
        var factures = await NumerosAsync(db, docs.Where(d => d.FactureId is not null).Select(d => d.FactureId!.Value));
        var etats = await EtatsCommandesAsync(db, docs.Where(d => d.Type == TypeAchat.Commande && d.Statut != StatutAchat.Brouillon).ToList());
        var resumes = docs.Select(d => new AchatResume(d.Id, d.Type, d.Statut, d.Numero, d.DateUtc, d.CreeLeUtc, d.FournisseurId, d.FournisseurNom,
            d.ReferenceFournisseur, d.Montant, payes.GetValueOrDefault(d.Id), d.SensSolde, d.FactureId is { } fid ? factures.GetValueOrDefault(fid) : null,
            d.NomUtilisateur, etats.TryGetValue(d.Id, out var e) ? e : null, d.Motif)).ToList();
        if (filtre.NonPayesSeulement) resumes = resumes.Where(r => r.Statut == StatutAchat.Valide && r.Reste > 0).ToList();
        return resumes;
    }

    public async Task<AchatDetail?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.DocumentsAchats.AsNoTracking().Include(x => x.Lignes).Include(x => x.Frais).Include(x => x.Fournisseur)
            .AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id);
        if (d is null) return null;
        var recues = d.Type == TypeAchat.Commande ? await QuantitesRecuesAsync(db, d.Lignes.Select(l => l.Id).ToList()) : [];
        var commandees = d.Type == TypeAchat.Reception
            ? await db.LignesAchats.AsNoTracking().Where(l => d.Lignes.Select(x => x.LigneCommandeId).Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Quantite)
            : [];
        var payes = await ComptesFournisseurs.PayesAsync(db, [d.Id]);
        var numeros = await NumerosAsync(db, new[] { d.CommandeId, d.FactureId }.Where(x => x is not null).Select(x => x!.Value));
        var lies = d.Type switch
        {
            TypeAchat.Commande => await db.DocumentsAchats.AsNoTracking().Where(r => r.CommandeId == d.Id && r.Statut == StatutAchat.Valide)
                .OrderBy(r => r.DateUtc).Select(r => r.Numero ?? "").ToListAsync(),
            TypeAchat.Facture => await db.DocumentsAchats.AsNoTracking().Where(r => r.FactureId == d.Id).OrderBy(r => r.DateUtc).Select(r => r.Numero ?? "").ToListAsync(),
            _ => [],
        };
        var etat = d.Type == TypeAchat.Commande && d.Statut != StatutAchat.Brouillon ? (await EtatsCommandesAsync(db, [d])).GetValueOrDefault(d.Id) : (EtatCommande?)null;
        var f = d.Fournisseur;
        return new AchatDetail(d.Id, d.Type, d.Statut, d.Numero, d.DateUtc, d.FournisseurId, d.FournisseurNom,
            f is null ? null : string.Join(", ", new[] { f.Adresse, f.Ville, f.Pays == "Algérie" ? null : f.Pays }.Where(x => !string.IsNullOrWhiteSpace(x))),
            f is null ? null : Identifiants(f), f?.Code, d.ReferenceFournisseur,
            d.CommandeId is { } cid ? numeros.GetValueOrDefault(cid) : null, d.FactureId is { } fid ? numeros.GetValueOrDefault(fid) : null, lies,
            d.DateEcheanceUtc, d.DateLivraisonPrevueUtc, d.Devise, d.TauxChange, d.TotalMarchandise, d.TotalFrais, d.FraisFournisseur, d.Montant,
            d.SensSolde, d.MontantFacture, payes.GetValueOrDefault(d.Id), d.Motif, d.Note, d.NomUtilisateur, d.Cloturee, etat,
            d.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneAchatDetail(l.Id, l.ArticleId, l.Code, l.Designation, l.ReferenceFournisseur, l.Quantite,
                l.PrixUnitaire, l.RemisePct, l.Total, l.Frais, l.CoutUnitaire, l.Emplacement, l.LigneCommandeId, l.MouvementeStock,
                recues.GetValueOrDefault(l.Id), l.LigneCommandeId is { } lc ? commandees.GetValueOrDefault(lc) : 0)).ToList(),
            d.Frais.Select(x => new FraisDetail(x.Type, x.Libelle, x.Montant, x.Repartition, x.PayeAuFournisseur)).ToList(),
            d.NombreImpressions, d.ModeleVersionId);
    }

    public async Task<int> NoterImpressionAsync(int id, int? modeleVersionId = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.DocumentsAchats.SingleOrDefaultAsync(x => x.Id == id);
        if (d is null) return 0;
        var avant = d.NombreImpressions;
        d.NombreImpressions++;
        d.ModeleVersionId ??= modeleVersionId;
        await db.SaveChangesAsync();
        return avant;
    }

    // ---------- Réapprovisionnement ----------

    /// <summary>
    /// Articles actifs dont le stock (plus ce qui est déjà commandé et pas encore reçu) est sous le minimum.
    /// Quantité proposée : jusqu'au stock maximum (ou deux fois le minimum si le maximum est vide).
    /// </summary>
    public async Task<IReadOnlyList<SuggestionAchat>> ReapprovisionnementAsync(int? fournisseurId = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var articles = await db.Articles.AsNoTracking().Where(a => a.Actif && a.StockMin > 0)
            .Select(a => new { a.Id, a.Code, a.Designation, a.StockQte, a.StockMin, a.StockMax, a.PrixAchatDernier }).ToListAsync();
        if (articles.Count == 0) return [];
        var enCommande = await EnCommandeAsync(db);
        var ids = articles.Select(a => a.Id).ToList();
        var fournis = await db.ArticleFournisseurs.AsNoTracking().Where(af => ids.Contains(af.ArticleId))
            .Select(af => new { af.ArticleId, af.FournisseurId, af.Fournisseur.Nom, af.Prefere, af.ReferenceFournisseur, af.DernierPrix, af.Fournisseur.Actif })
            .ToListAsync();
        var resultat = new List<SuggestionAchat>();
        foreach (var a in articles)
        {
            var commande = enCommande.GetValueOrDefault(a.Id);
            if (a.StockQte + commande >= a.StockMin) continue;
            var cible = a.StockMax > a.StockMin ? a.StockMax : a.StockMin * 2;
            var quantite = Math.Ceiling(cible - a.StockQte - commande);
            if (quantite <= 0) continue;
            var choix = fournis.Where(x => x.ArticleId == a.Id && x.Actif).OrderByDescending(x => x.Prefere).ThenBy(x => x.DernierPrix <= 0).ThenBy(x => x.DernierPrix).FirstOrDefault();
            if (fournisseurId is { } fid && choix?.FournisseurId != fid) continue;
            resultat.Add(new SuggestionAchat(a.Id, a.Code, a.Designation, a.StockQte, a.StockMin, a.StockMax, commande, quantite,
                choix?.FournisseurId, choix?.Nom, choix?.ReferenceFournisseur, choix?.DernierPrix > 0 ? choix.DernierPrix : a.PrixAchatDernier));
        }
        return resultat.OrderBy(s => s.FournisseurNom ?? "￿").ThenBy(s => s.Code).ToList();
    }

    /// <summary>Crée une commande brouillon par fournisseur avec les articles choisis ; renvoie leurs identifiants.</summary>
    public async Task<Resultat<IReadOnlyList<int>>> CreerCommandesAsync(IReadOnlyList<(int ArticleId, int FournisseurId, decimal Quantite)> choix)
    {
        if (!session.Peut(Permissions.AchatsGerer)) return Resultat<IReadOnlyList<int>>.Echec(Refus);
        if (choix.Count == 0) return Resultat<IReadOnlyList<int>>.Echec("Choisissez au moins un article (avec un fournisseur).");
        var ids = new List<int>();
        foreach (var groupe in choix.Where(c => c.Quantite > 0).GroupBy(c => c.FournisseurId))
        {
            var r = await EnregistrerBrouillonAsync(new AchatSaisie
            {
                Type = TypeAchat.Commande, FournisseurId = groupe.Key,
                Lignes = groupe.Select(c => new LigneAchatSaisie(c.ArticleId, c.Quantite)).ToList(),
                Note = "Proposée par le réapprovisionnement",
            });
            if (!r.Ok) return Resultat<IReadOnlyList<int>>.Echec(r.Erreur!);
            ids.Add(r.Valeur);
        }
        return Resultat<IReadOnlyList<int>>.Succes(ids);
    }

    // ---------- Interne ----------

    /// <summary>Crée ou met à jour le document (brouillon) d'après la saisie : fournisseur, lignes, frais, totaux en DA.</summary>
    private async Task<Resultat<DocumentAchat>> PreparerAsync(TruckPartsDbContext db, AchatSaisie saisie)
    {
        DocumentAchat d;
        if (saisie.Id is { } id)
        {
            d = (await db.DocumentsAchats.Include(x => x.Lignes).Include(x => x.Frais).AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id))!;
            if (d is null) return Resultat<DocumentAchat>.Echec("Document introuvable.");
            if (d.Statut != StatutAchat.Brouillon) return Resultat<DocumentAchat>.Echec("Ce document est déjà validé.");
            if (d.Type != saisie.Type) return Resultat<DocumentAchat>.Echec("Le type d'un document ne change pas.");
            db.LignesAchats.RemoveRange(d.Lignes);
            db.FraisApproche.RemoveRange(d.Frais);
            d.Lignes.Clear();
            d.Frais.Clear();
        }
        else
        {
            d = new DocumentAchat { Type = saisie.Type, CreeLeUtc = horloge.GetUtcNow().UtcDateTime };
            db.DocumentsAchats.Add(d);
        }

        Fournisseur? fournisseur = null;
        if (saisie.Type != TypeAchat.Sortie)
        {
            if (saisie.FournisseurId is not { } fid) return Resultat<DocumentAchat>.Echec("Choisissez le fournisseur.");
            fournisseur = await db.Fournisseurs.SingleOrDefaultAsync(f => f.Id == fid);
            if (fournisseur is null) return Resultat<DocumentAchat>.Echec("Fournisseur introuvable.");
            if (!fournisseur.Actif) return Resultat<DocumentAchat>.Echec("Ce fournisseur est désactivé.");
        }
        if (saisie.TauxChange <= 0) return Resultat<DocumentAchat>.Echec("Le taux de change doit être positif.");
        if (saisie.Lignes.Any(l => l.Quantite <= 0)) return Resultat<DocumentAchat>.Echec("Chaque ligne doit avoir une quantité positive.");
        if (saisie.Lignes.Any(l => l.PrixUnitaire < 0 || l.RemisePct is < 0 or > 100)) return Resultat<DocumentAchat>.Echec("Prix ou remise invalide.");
        if (saisie.Frais.Any(f => f.Montant < 0)) return Resultat<DocumentAchat>.Echec("Un frais ne peut pas être négatif.");
        if (saisie.Frais.Count > 0 && saisie.Type is not (TypeAchat.Reception or TypeAchat.Facture))
            return Resultat<DocumentAchat>.Echec("Les frais d'approche se saisissent sur une réception.");

        d.FournisseurId = fournisseur?.Id;
        d.FournisseurNom = fournisseur?.Nom ?? "";
        d.ReferenceFournisseur = Outils.Nettoyer(saisie.ReferenceFournisseur);
        d.CommandeId = saisie.Type == TypeAchat.Reception ? saisie.CommandeId : null;
        d.DateEcheanceUtc = saisie.DateEcheanceUtc;
        d.DateLivraisonPrevueUtc = saisie.DateLivraisonPrevueUtc;
        d.Devise = string.IsNullOrWhiteSpace(saisie.Devise) ? "DA" : saisie.Devise.Trim().ToUpperInvariant();
        d.TauxChange = d.Devise == "DA" ? 1 : saisie.TauxChange;
        d.MontantFacture = saisie.Type == TypeAchat.Facture ? saisie.MontantFacture : null;
        d.Motif = Outils.Nettoyer(saisie.Motif);
        d.Note = Outils.Nettoyer(saisie.Note);
        d.UtilisateurId = session.UtilisateurId;
        d.NomUtilisateur = session.NomUtilisateur;

        var ordre = 0;
        foreach (var s in saisie.Lignes)
        {
            var ligne = new LigneAchat { Ordre = ++ordre, Quantite = s.Quantite, RemisePct = s.RemisePct, LigneCommandeId = s.LigneCommandeId, MouvementeStock = s.MouvementeStock };
            if (s.ArticleId is { } aid)
            {
                var a = await db.Articles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == aid);
                if (a is null) return Resultat<DocumentAchat>.Echec("Article introuvable.");
                var af = fournisseur is null ? null : await db.ArticleFournisseurs.AsNoTracking().SingleOrDefaultAsync(x => x.ArticleId == aid && x.FournisseurId == fournisseur.Id);
                ligne.ArticleId = aid;
                ligne.Code = a.Code;
                ligne.Designation = string.IsNullOrWhiteSpace(s.Designation) ? a.Designation : s.Designation.Trim();
                ligne.ReferenceFournisseur = Outils.Nettoyer(s.ReferenceFournisseur) ?? af?.ReferenceFournisseur;
                ligne.PrixUnitaire = s.PrixUnitaire ?? (saisie.Type == TypeAchat.Sortie ? a.Pmp : af?.DernierPrix > 0 ? af.DernierPrix : a.PrixAchatDernier);
                ligne.PoidsUnitaireKg = s.PoidsUnitaireKg ?? a.PoidsKg ?? 0;
                ligne.Emplacement = Outils.Nettoyer(s.Emplacement)?.ToUpperInvariant();
            }
            else
            {
                // Ligne libre : seulement l'ancienne pièce d'un retour (consigne), hors stock.
                if (saisie.Type != TypeAchat.Retour || string.IsNullOrWhiteSpace(s.Designation))
                    return Resultat<DocumentAchat>.Echec("Chaque ligne doit être un article (une ligne libre n'est possible que pour renvoyer une ancienne pièce).");
                ligne.Code = "";
                ligne.Designation = s.Designation.Trim();
                ligne.ReferenceFournisseur = Outils.Nettoyer(s.ReferenceFournisseur);
                ligne.PrixUnitaire = s.PrixUnitaire ?? 0;
                ligne.MouvementeStock = false;
            }
            ligne.Total = Arrondi(ligne.Quantite * ligne.PrixUnitaire * (1 - ligne.RemisePct / 100m) * d.TauxChange);
            d.Lignes.Add(ligne);
        }
        foreach (var f in saisie.Frais.Where(f => f.Montant > 0))
            d.Frais.Add(new FraisApproche { Type = f.Type, Libelle = Outils.Nettoyer(f.Libelle), Montant = f.Montant, Repartition = f.Repartition, PayeAuFournisseur = f.PayeAuFournisseur });

        RepartirFrais(d);
        d.TotalMarchandise = d.Lignes.Sum(l => l.Total);
        d.TotalFrais = d.Frais.Sum(f => f.Montant);
        d.FraisFournisseur = d.Frais.Where(f => f.PayeAuFournisseur).Sum(f => f.Montant);
        d.Montant = d.TotalMarchandise + d.FraisFournisseur;
        return Resultat<DocumentAchat>.Succes(d);
    }

    /// <summary>
    /// Répartit chaque frais sur les lignes (au prorata de la valeur, du poids ou des quantités) et calcule le coût de
    /// revient unitaire. Le dernier centime va à la ligne la plus grosse, pour que la somme tombe juste.
    /// </summary>
    public static void RepartirFrais(DocumentAchat d)
    {
        foreach (var l in d.Lignes) l.Frais = 0;
        var lignes = d.Lignes.Where(l => l.MouvementeStock || d.Type != TypeAchat.Retour).ToList();
        foreach (var f in d.Frais)
        {
            if (lignes.Count == 0 || f.Montant == 0) continue;
            decimal Base(LigneAchat l) => f.Repartition switch
            {
                RepartitionFrais.Poids => l.Quantite * l.PoidsUnitaireKg,
                RepartitionFrais.Quantite => l.Quantite,
                _ => l.Total,
            };
            var total = lignes.Sum(Base);
            // Sans poids (ou sans valeur) : on retombe sur la quantité.
            Func<LigneAchat, decimal> cle = total > 0 ? Base : l => l.Quantite;
            if (total <= 0) total = lignes.Sum(l => l.Quantite);
            decimal reparti = 0;
            foreach (var l in lignes)
            {
                var part = Arrondi(f.Montant * cle(l) / total);
                l.Frais += part;
                reparti += part;
            }
            lignes.MaxBy(l => cle(l))!.Frais += f.Montant - reparti;
        }
        foreach (var l in d.Lignes)
            l.CoutUnitaire = l.Quantite > 0 ? Math.Round((l.Total + l.Frais) / l.Quantite, 2, MidpointRounding.AwayFromZero) : 0;
    }

    /// <summary>Réception d'une commande : même fournisseur, commande ouverte, pas plus que ce qui reste à recevoir.</summary>
    private static async Task<string?> VerifierCommandeAsync(TruckPartsDbContext db, DocumentAchat d)
    {
        if (d.CommandeId is not { } cid)
        {
            if (d.Lignes.Any(l => l.LigneCommandeId is not null)) return "Ligne de commande sans commande.";
            return null;
        }
        var c = await db.DocumentsAchats.Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Id == cid);
        if (c is null || c.Type != TypeAchat.Commande || c.Statut != StatutAchat.Valide) return "La commande n'existe pas ou n'est pas validée.";
        if (c.FournisseurId != d.FournisseurId) return "La commande est d'un autre fournisseur.";
        if (c.Cloturee) return "Cette commande est clôturée.";
        var recues = await QuantitesRecuesAsync(db, c.Lignes.Select(l => l.Id).ToList());
        foreach (var groupe in d.Lignes.Where(l => l.LigneCommandeId is not null).GroupBy(l => l.LigneCommandeId!.Value))
        {
            var lc = c.Lignes.FirstOrDefault(l => l.Id == groupe.Key);
            if (lc is null) return "Une ligne ne fait pas partie de la commande.";
            var reste = lc.Quantite - recues.GetValueOrDefault(lc.Id);
            if (groupe.Sum(l => l.Quantite) > reste)
                return $"{lc.Code} : {groupe.Sum(l => l.Quantite):0.###} reçus pour {reste:0.###} encore attendus sur la commande. Ajoutez le surplus comme ligne hors commande.";
        }
        return null;
    }

    /// <summary>
    /// Entrée en stock au coût de revient (PMP mis à jour), dernier prix et référence chez le fournisseur,
    /// emplacement principal donné à un article qui n'en a pas. Le magasin doit le montant au fournisseur.
    /// </summary>
    private async Task<string?> EntrerEnStockAsync(TruckPartsDbContext db, DocumentAchat d, DateTime maintenant)
    {
        foreach (var l in d.Lignes)
        {
            if (l.ArticleId is not { } aid) continue;
            var article = await db.Articles.Include(a => a.Emplacements).SingleAsync(a => a.Id == aid);
            Emplacement? destination = null;
            if (l.Emplacement is { } code)
            {
                var tel = CodesEmplacement.Normaliser(code);
                var simple = CodesEmplacement.Simplifier(code);
                destination = await db.Emplacements.Include(e => e.Zone).Where(e => (e.Code == tel || e.Code == simple) && e.Actif)
                    .OrderBy(e => e.Code == tel ? 0 : 1).FirstOrDefaultAsync();
                if (destination is null && (article.Emplacements.Count == 0 || StockService.ModeDetaille(db)))
                    return $"L'emplacement {code} n'existe pas (créez-le dans Emplacements, ou laissez la case vide).";
                if (destination is not null && article.Emplacements.Count == 0)
                    article.Emplacements.Add(new ArticleEmplacement { EmplacementId = destination.Id, Emplacement = destination, Principal = true });
            }
            StockService.Appliquer(db, article, l.Quantite, TypeMouvement.Achat, l.CoutUnitaire, null, d.Numero, session, maintenant, destination);

            var af = await db.ArticleFournisseurs.SingleOrDefaultAsync(x => x.ArticleId == aid && x.FournisseurId == d.FournisseurId);
            if (af is null)
            {
                af = new ArticleFournisseur { ArticleId = aid, FournisseurId = d.FournisseurId!.Value, Prefere = !await db.ArticleFournisseurs.AnyAsync(x => x.ArticleId == aid) };
                db.ArticleFournisseurs.Add(af);
            }
            af.DernierPrix = Arrondi(l.PrixUnitaire * (1 - l.RemisePct / 100m));
            if (l.ReferenceFournisseur is { } rf)
            {
                af.ReferenceFournisseur = rf;
                af.ReferenceNormalisee = Normalisation.Reference(rf);
            }
        }
        d.SensSolde = 1;
        d.MouvementeStock = d.Lignes.Any(l => l.ArticleId is not null);
        return null;
    }

    private static async Task<Dictionary<int, decimal>> QuantitesRecuesAsync(TruckPartsDbContext db, IReadOnlyCollection<int> lignesCommande)
    {
        if (lignesCommande.Count == 0) return [];
        var lignes = await db.LignesAchats.AsNoTracking()
            .Where(l => l.LigneCommandeId != null && lignesCommande.Contains(l.LigneCommandeId.Value))
            .Join(db.DocumentsAchats.Where(r => r.Type == TypeAchat.Reception && r.Statut == StatutAchat.Valide), l => l.DocumentId, r => r.Id, (l, _) => new { l.LigneCommandeId, l.Quantite })
            .ToListAsync();
        return lignes.GroupBy(l => l.LigneCommandeId!.Value).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantite));
    }

    /// <summary>Quantité commandée et pas encore reçue, par article (commandes validées non clôturées).</summary>
    private static async Task<Dictionary<int, decimal>> EnCommandeAsync(TruckPartsDbContext db)
    {
        var lignes = await db.LignesAchats.AsNoTracking()
            .Join(db.DocumentsAchats.Where(c => c.Type == TypeAchat.Commande && c.Statut == StatutAchat.Valide && !c.Cloturee), l => l.DocumentId, c => c.Id, (l, _) => l)
            .Where(l => l.ArticleId != null).Select(l => new { l.Id, l.ArticleId, l.Quantite }).ToListAsync();
        var recues = await QuantitesRecuesAsync(db, lignes.Select(l => l.Id).ToList());
        return lignes.GroupBy(l => l.ArticleId!.Value).ToDictionary(g => g.Key, g => g.Sum(l => Math.Max(l.Quantite - recues.GetValueOrDefault(l.Id), 0)));
    }

    private static async Task<Dictionary<int, EtatCommande>> EtatsCommandesAsync(TruckPartsDbContext db, IReadOnlyList<DocumentAchat> commandes)
    {
        if (commandes.Count == 0) return [];
        var ids = commandes.Select(c => c.Id).ToList();
        var lignes = await db.LignesAchats.AsNoTracking().Where(l => ids.Contains(l.DocumentId)).Select(l => new { l.Id, l.DocumentId, l.Quantite }).ToListAsync();
        var recues = await QuantitesRecuesAsync(db, lignes.Select(l => l.Id).ToList());
        var etats = new Dictionary<int, EtatCommande>();
        foreach (var c in commandes)
        {
            var siennes = lignes.Where(l => l.DocumentId == c.Id).ToList();
            var recu = siennes.Sum(l => Math.Min(recues.GetValueOrDefault(l.Id), l.Quantite));
            var total = siennes.Sum(l => l.Quantite);
            etats[c.Id] = recu >= total && total > 0 ? EtatCommande.Recue
                : c.Cloturee ? EtatCommande.Cloturee
                : recu > 0 ? EtatCommande.Partielle : EtatCommande.EnAttente;
        }
        return etats;
    }

    private static async Task<Dictionary<int, string>> NumerosAsync(TruckPartsDbContext db, IEnumerable<int> ids)
    {
        var liste = ids.Distinct().ToList();
        if (liste.Count == 0) return [];
        return await db.DocumentsAchats.AsNoTracking().Where(d => liste.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Numero ?? "");
    }

    internal static string Identifiants(Fournisseur f) =>
        string.Join(" · ", new[] { Prefixe("RC ", f.Rc), Prefixe("NIF ", f.Nif), Prefixe("NIS ", f.Nis), Prefixe("AI ", f.Ai) }.Where(x => x is not null));

    private static string? Prefixe(string prefixe, string? valeur) => string.IsNullOrWhiteSpace(valeur) ? null : prefixe + valeur.Trim();

    private static decimal Arrondi(decimal montant) => Math.Round(montant, 2, MidpointRounding.AwayFromZero);

    private static string Montants(decimal montant) => $"{montant.ToString("#,0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} DA";
}
