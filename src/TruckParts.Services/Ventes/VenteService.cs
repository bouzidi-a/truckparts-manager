using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;
using TruckParts.Services.Tiers;

namespace TruckParts.Services.Ventes;

/// <summary>Une ligne saisie. Prix vide : prix du niveau du client. Pour un avoir, <see cref="LigneOrigineId"/> désigne la ligne retournée.</summary>
public sealed record LigneSaisie(
    int? ArticleId, decimal Quantite, decimal? PrixUnitaire = null, decimal? RemisePct = null, string? Designation = null,
    bool AnciennePieceRendue = false, bool RetourEnStock = true, int? LigneOrigineId = null);

public sealed class DocumentSaisie
{
    /// <summary>Brouillon ou vente en attente à reprendre ; vide pour un nouveau document.</summary>
    public int? Id { get; set; }
    public TypeDocument Type { get; set; } = TypeDocument.Ticket;
    public int ClientId { get; set; }
    public int? VehiculeClientId { get; set; }
    public List<LigneSaisie> Lignes { get; set; } = [];
    public bool Chiffre { get; set; } = true;
    public DateTime? DateValiditeUtc { get; set; }
    public DateTime? DateEcheanceUtc { get; set; }
    public string? Note { get; set; }

    /// <summary>Document converti (devis → BL…).</summary>
    public int? OrigineId { get; set; }

    /// <summary>Facture rectificative : la facture (non payée) qu'elle annule et remplace.</summary>
    public int? RectifieId { get; set; }
}

public sealed record PaiementSaisie(
    ModePaiement Mode, decimal Montant, string? NumeroCheque = null, string? Banque = null, DateTime? DateEcheanceUtc = null);

/// <summary>Ce qu'il faut savoir d'un article au moment de l'ajouter à une vente.</summary>
public sealed record LigneProposee(
    int ArticleId, string Code, string Designation, string? Reference, string? Emplacement, decimal Stock,
    decimal PrixUnitaire, decimal RemisePct, decimal ConsigneUnitaire, decimal Cout, bool Actif);

public sealed record DocumentResume(
    int Id, TypeDocument Type, StatutDocument Statut, string? Numero, DateTime? DateUtc, DateTime CreeLeUtc,
    int ClientId, string ClientNom, decimal NetAPayer, decimal Paye, int SensSolde, string? FactureNumero, string NomUtilisateur)
{
    public string TypeLibelle => Libelles.Document(Type);
    public string StatutLibelle => Libelles.Statut(Statut);
    public decimal Reste => SensSolde == 0 ? 0 : NetAPayer - Math.Abs(Paye);
    public bool Solde => Statut == StatutDocument.Valide && Reste <= 0;
}

public sealed record FiltreDocuments(
    TypeDocument? Type = null, int? ClientId = null, DateTime? DuUtc = null, DateTime? AuUtc = null, string? Texte = null,
    bool NonPayesSeulement = false, bool NonFacturesSeulement = false, StatutDocument? Statut = null, int Maximum = 500);

public sealed record LigneDetail(
    int Id, int? ArticleId, string Code, string Designation, string? Reference, string? Emplacement, decimal Quantite,
    decimal PrixUnitaire, decimal RemisePct, decimal ConsigneUnitaire, decimal Total, decimal QuantiteRetournee, bool RetourEnStock);

public sealed record PaiementDetail(string Numero, DateTime DateUtc, ModePaiement Mode, decimal Montant, int Sens, string? NumeroCheque, string? Banque)
{
    public string ModeLibelle => Libelles.Mode(Mode);
}

/// <summary>Tout un document, pour l'afficher ou l'imprimer.</summary>
public sealed record DocumentDetail(
    int Id, TypeDocument Type, StatutDocument Statut, string? Numero, DateTime? DateUtc, int ClientId, string ClientNom,
    string? ClientAdresse, string? ClientIdentifiants, bool ClientEstComptoir, string NomUtilisateur, bool Chiffre,
    DateTime? DateValiditeUtc, DateTime? DateEcheanceUtc, string? Note, string? OrigineNumero, string? FactureNumero,
    IReadOnlyList<string> NumerosRepris, decimal TotalBrut, decimal TotalRemise, decimal TotalConsigne, decimal NetAPayer,
    int SensSolde, decimal Paye, IReadOnlyList<LigneDetail> Lignes, IReadOnlyList<PaiementDetail> Paiements, int NombreImpressions,
    VehiculeSaisie? Vehicule, int? ModeleVersionId = null, string? ClientCode = null, decimal TotalAcomptes = 0,
    IReadOnlyList<string>? NumerosAcomptes = null, decimal AcomptesVerses = 0)
{
    public string TypeLibelle => Libelles.Document(Type);
    public decimal Reste => SensSolde == 0 ? 0 : NetAPayer - Math.Abs(Paye);
    public string MontantEnLettres => Domain.MontantEnLettres.Ecrire(NetAPayer);
}

public sealed record ConsigneResume(
    int Id, int ClientId, string ClientNom, int ArticleId, string ArticleCode, string ArticleDesignation, string DocumentNumero,
    DateTime DateUtc, decimal Quantite, decimal Montant, StatutConsigne Statut, decimal MontantRembourse);

/// <summary>
/// Ventes (docs/03 M4–M6, docs/08) : brouillons et ventes en attente, validation (numéro sans trou, stock, solde,
/// paiements, consignes, plafond de crédit, prix sous le coût), conversions, factures de tickets et de BL, avoirs,
/// retours de consigne. Tout se fait dans une seule transaction : en cas d'erreur, rien n'est enregistré.
/// </summary>
public sealed class VenteService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de vendre.";
    public const int ValiditeDevisJours = 15;

    // ---------- Saisie ----------

    /// <summary>Article prêt à ajouter à la vente d'un client : son prix, sa remise, sa consigne, son stock.</summary>
    public async Task<LigneProposee?> PreparerLigneAsync(int articleId, int clientId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var a = await db.Articles.AsNoTracking()
            .Include(x => x.References).Include(x => x.Emplacements).ThenInclude(e => e.Emplacement)
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == articleId);
        var c = await db.Clients.AsNoTracking().SingleOrDefaultAsync(x => x.Id == clientId);
        if (a is null || c is null) return null;
        return new LigneProposee(a.Id, a.Code, a.Designation,
            a.References.Where(r => r.Type == TypeReference.OE).OrderBy(r => r.Id).Select(r => r.Numero).FirstOrDefault(),
            a.Emplacements.FirstOrDefault(e => e.Principal)?.Emplacement.Code, a.StockQte,
            ClientService.PrixPourNiveau(a, c.NiveauPrix), c.RemisePct, ConsigneDe(a), Cout(a), a.Actif);
    }

    /// <summary>Enregistre un brouillon ou met une vente en attente (sans numéro, sans effet).</summary>
    public async Task<Resultat<int>> EnregistrerBrouillonAsync(DocumentSaisie saisie, bool enAttente)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int>.Echec(Refus);
        if (saisie.Type is TypeDocument.Avoir or TypeDocument.RetourConsigne) return Resultat<int>.Echec("Un avoir se crée depuis le document d'origine.");
        await using var db = await fabrique.CreateDbContextAsync();
        var preparation = await PreparerAsync(db, saisie, brouillon: true);
        if (!preparation.Ok) return Resultat<int>.Echec(preparation.Erreur!);
        var document = preparation.Valeur!;
        document.Statut = enAttente ? StatutDocument.EnAttente : StatutDocument.Brouillon;
        await db.SaveChangesAsync();
        return Resultat<int>.Succes(document.Id);
    }

    /// <summary>Ventes mises en attente (de tous les vendeurs), la plus récente d'abord.</summary>
    public Task<IReadOnlyList<DocumentResume>> VentesEnAttenteAsync() =>
        ListerAsync(new FiltreDocuments(Statut: StatutDocument.EnAttente));

    /// <summary>Recharge un brouillon ou une vente en attente pour la reprendre.</summary>
    public async Task<DocumentSaisie?> ReprendreAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.Documents.AsNoTracking().Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Id == id);
        if (d is null || d.Statut is not (StatutDocument.Brouillon or StatutDocument.EnAttente)) return null;
        return new DocumentSaisie
        {
            Id = d.Id, Type = d.Type, ClientId = d.ClientId, VehiculeClientId = d.VehiculeClientId, Chiffre = d.Chiffre,
            DateValiditeUtc = d.DateValiditeUtc, DateEcheanceUtc = d.DateEcheanceUtc, Note = d.Note, OrigineId = d.OrigineId,
            Lignes = d.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneSaisie(l.ArticleId, l.Quantite, l.PrixUnitaire, l.RemisePct,
                l.Designation, AnciennePieceRendue: l.ConsigneUnitaire == 0)).ToList(),
        };
    }

    /// <summary>Supprime un brouillon ou une vente en attente (jamais un document validé).</summary>
    public async Task<Resultat> SupprimerBrouillonAsync(int id)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.Documents.SingleOrDefaultAsync(x => x.Id == id);
        if (d is null) return Resultat.Succes;
        if (d.Statut is not (StatutDocument.Brouillon or StatutDocument.EnAttente))
            return Resultat.Echec("Un document validé ne se supprime pas : faites un avoir.");
        db.Documents.Remove(d);
        await db.SaveChangesAsync();
        return Resultat.Succes;
    }

    // ---------- Validation ----------

    /// <summary>
    /// Valide un ticket, un BL, une facture, un devis ou une proforma, avec ses paiements (vides = à crédit).
    /// Renvoie l'identifiant du document validé.
    /// </summary>
    public async Task<Resultat<int>> ValiderAsync(DocumentSaisie saisie, IReadOnlyList<PaiementSaisie>? paiements = null)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int>.Echec(Refus);
        if (saisie.Type is TypeDocument.Avoir or TypeDocument.RetourConsigne)
            return Resultat<int>.Echec("Un avoir se crée depuis le document d'origine.");
        if (saisie.RectifieId is not null && saisie.Type != TypeDocument.Facture)
            return Resultat<int>.Echec("Une facture rectificative est une facture.");
        paiements ??= [];
        if (TypesDocument.EstOffre(saisie.Type) && paiements.Count > 0)
            return Resultat<int>.Echec("Un devis ou une proforma ne s'encaisse pas : convertissez-le d'abord en vente.");
        if (paiements.Any(p => p.Montant <= 0)) return Resultat<int>.Echec("Chaque paiement doit être positif.");
        if (paiements.Any(p => p.Mode == ModePaiement.Cheque && string.IsNullOrWhiteSpace(p.NumeroCheque)))
            return Resultat<int>.Echec("Indiquez le numéro du chèque.");

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var preparation = await PreparerAsync(db, saisie, brouillon: false);
        if (!preparation.Ok) return Resultat<int>.Echec(preparation.Erreur!);
        var document = preparation.Valeur!;
        var client = await db.Clients.SingleAsync(c => c.Id == saisie.ClientId);
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var auditsSupplementaires = new List<(string Action, string Details)>();

        if (!client.Actif) return Resultat<int>.Echec("Ce client est désactivé.");

        // Facture rectificative (docs/08 §3.9) : l'ancienne facture, non payée, est annulée et son stock revient.
        Document? remplacee = null;
        if (saisie.RectifieId is { } rectifieId)
        {
            remplacee = await db.Documents.Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == rectifieId);
            var refus = remplacee is null ? "La facture à rectifier n'existe pas."
                : remplacee.Type != TypeDocument.Facture || remplacee.Statut != StatutDocument.Valide ? "Seule une facture validée se rectifie."
                : !remplacee.MouvementeStock ? "Cette facture reprend des tickets ou des BL : corrigez-la par un avoir."
                : await db.AffectationsReglements.AnyAsync(a => a.DocumentId == rectifieId) ? "Cette facture a déjà reçu un paiement : faites un avoir."
                : await db.Documents.AnyAsync(a => a.OrigineId == rectifieId && a.Type == TypeDocument.Avoir && a.Statut == StatutDocument.Valide) ? "Cette facture a déjà un avoir : faites un autre avoir."
                : await db.Consignes.AnyAsync(c => c.DocumentId == rectifieId) ? "Cette facture porte des consignes : faites un avoir."
                : null;
            if (refus is not null) return Resultat<int>.Echec(refus);
        }

        // Acomptes (docs/08 §3.7) : ceux de la commande d'origine (ou de la facture rectifiée) sont déduits.
        var acomptes = new List<Document>();
        if (TypesDocument.EstVente(saisie.Type))
        {
            if (saisie.OrigineId is { } origineAcompte)
                acomptes.AddRange(await db.Documents.Where(a => a.Type == TypeDocument.FactureAcompte && a.Statut == StatutDocument.Valide
                    && a.OrigineId == origineAcompte && a.FactureId == null).ToListAsync());
            if (remplacee is not null)
                acomptes.AddRange(await db.Documents.Where(a => a.Type == TypeDocument.FactureAcompte && a.FactureId == remplacee.Id).ToListAsync());
            if (acomptes.Any(a => a.ClientId != saisie.ClientId))
                return Resultat<int>.Echec("Les acomptes de cette commande sont à un autre client : gardez le même client.");
            document.TotalAcomptes = acomptes.Sum(a => a.NetAPayer);
            document.NetAPayer -= document.TotalAcomptes;
        }

        // Prix sous le coût (docs/03 M4) : refusé sans le droit « ventes.sous_cout ».
        if (!TypesDocument.EstOffre(saisie.Type))
        {
            var sousCout = document.Lignes.Where(l => l.ArticleId is not null && l.CoutUnitaire > 0 && l.Quantite > 0
                && l.Total / l.Quantite < l.CoutUnitaire).ToList();
            if (sousCout.Count > 0)
            {
                if (!session.Peut(Permissions.VendreSousCout))
                    return Resultat<int>.Echec($"Prix en dessous du prix de revient pour {string.Join(", ", sousCout.Select(l => l.Code))}. Un gérant doit valider cette vente.");
                auditsSupplementaires.Add((AuditActions.VenteSousCout, string.Join(", ", sousCout.Select(l => $"{l.Code} à {Montants.Texte(l.Total / l.Quantite)} (coût {Montants.Texte(l.CoutUnitaire)})"))));
            }
        }

        var totalPaye = paiements.Sum(p => p.Montant);
        if (totalPaye > document.NetAPayer)
            return Resultat<int>.Echec($"Les paiements ({Montants.Texte(totalPaye)}) dépassent le net à payer ({Montants.Texte(document.NetAPayer)}). Saisissez en espèces le montant dû ; la monnaie rendue n'est pas un paiement.");

        int? sessionId = null;
        if (paiements.Any(p => p.Mode == ModePaiement.Especes))
        {
            var caisse = await CaisseService.SessionOuverte(db, session.UtilisateurId!.Value);
            if (caisse is null) return Resultat<int>.Echec("Ouvrez d'abord votre caisse pour encaisser des espèces.");
            sessionId = caisse.Id;
        }

        if (TypesDocument.EstVente(saisie.Type))
        {
            document.SensSolde = 1;
            document.MouvementeStock = true;

            // Crédit : le reste à payer s'ajoute au solde du client (docs/03 M2 — plafond, blocage).
            var reste = document.NetAPayer - totalPaye;
            if (reste > 0)
            {
                if (client.EstComptoir)
                    return Resultat<int>.Echec("Le client comptoir paie comptant : encaissez la totalité ou choisissez un client.");
                var soldeApres = await ComptesClients.SoldeAsync(db, client.Id) + reste;
                var raison = client.Bloque ? "client bloqué (vente au comptant seulement)"
                    : client.PlafondCredit <= 0 ? "pas de crédit autorisé pour ce client (plafond à 0)"
                    : soldeApres > client.PlafondCredit ? $"le solde passerait à {Montants.Texte(soldeApres)} pour un plafond de {Montants.Texte(client.PlafondCredit)}"
                    : null;
                if (raison is not null)
                {
                    if (!session.Peut(Permissions.CreditDepasser))
                        return Resultat<int>.Echec($"Vente à crédit refusée : {raison}. Encaissez la totalité ou demandez à un gérant.");
                    auditsSupplementaires.Add((AuditActions.CreditDepasse, $"{client.Code} : {raison}, reste à payer {Montants.Texte(reste)}"));
                }
            }
        }
        else if (saisie.Type == TypeDocument.FactureAcompte)
        {
            // Le client doit l'acompte (il le paie en général tout de suite) ; pas de stock.
            document.SensSolde = 1;
            document.MouvementeStock = false;
            if (client.EstComptoir && totalPaye < document.NetAPayer)
                return Resultat<int>.Echec("Le client comptoir paie l'acompte tout de suite : encaissez-le en entier.");
        }
        else
        {
            document.SensSolde = 0;
            document.MouvementeStock = false;
            document.DateValiditeUtc ??= maintenant.Date.AddDays(ValiditeDevisJours);
        }

        document.Statut = StatutDocument.Valide;
        document.DateUtc = maintenant;
        document.Numero = await NumerotationService.PrendreAsync(db, TypesDocument.Prefixe(document.Type), maintenant.Year);
        document.ClientNom = client.Nom;
        document.ClientAdresse = string.Join(", ", new[] { client.Adresse, client.Ville }.Where(x => !string.IsNullOrWhiteSpace(x)));
        document.ClientIdentifiants = Identifiants(client);
        if (document.SensSolde > 0 && client.DelaiPaiementJours > 0) document.DateEcheanceUtc ??= maintenant.Date.AddDays(client.DelaiPaiementJours);

        if (remplacee is not null)
        {
            document.Note = $"Facture rectificative : annule et remplace la facture {remplacee.Numero} du {remplacee.DateUtc:dd/MM/yyyy}." +
                (string.IsNullOrWhiteSpace(document.Note) ? "" : " " + document.Note);
            document.OrigineId ??= remplacee.Id;
        }

        await db.SaveChangesAsync(); // l'identifiant du document est nécessaire aux mouvements et consignes

        foreach (var a in acomptes) a.FactureId = document.Id;
        if (remplacee is not null)
        {
            remplacee.Statut = StatutDocument.Annule;
            remplacee.Note = $"Annulée et remplacée par la facture rectificative {document.Numero}." + (string.IsNullOrWhiteSpace(remplacee.Note) ? "" : " " + remplacee.Note);
            var articlesRemplaces = await ArticlesAsync(db, remplacee.Lignes);
            foreach (var l in remplacee.Lignes.Where(l => l.ArticleId is not null))
                StockService.Appliquer(db, articlesRemplaces[l.ArticleId!.Value], l.Quantite, TypeMouvement.RetourClient, l.CoutUnitaire,
                    $"Annulation de {remplacee.Numero} (facture rectificative)", document.Numero, session, maintenant);
            auditsSupplementaires.Add((AuditActions.DocumentAnnule, $"{remplacee.Numero} annulée et remplacée par {document.Numero}"));
        }

        if (document.MouvementeStock)
        {
            var articles = await ArticlesAsync(db, document.Lignes);
            foreach (var l in document.Lignes.Where(l => l.ArticleId is not null))
            {
                var article = articles[l.ArticleId!.Value];
                StockService.Appliquer(db, article, -l.Quantite, TypeMouvement.Vente, l.CoutUnitaire,
                    $"{Libelles.Document(document.Type)} {client.Nom}", document.Numero, session, maintenant);
                if (l.ConsigneUnitaire > 0)
                    db.Consignes.Add(new Consigne
                    {
                        ClientId = client.Id, ArticleId = article.Id, DocumentId = document.Id,
                        Quantite = l.Quantite, Montant = Math.Round(l.ConsigneUnitaire * l.Quantite, 2),
                    });
            }
        }

        foreach (var p in paiements)
            await AjouterReglementAsync(db, client.Id, 1, p, sessionId, [(document, p.Montant)], maintenant);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        await audit.EnregistrerAsync(AuditActions.DocumentValide, "Document", document.Id.ToString(),
            $"{document.Numero} — {client.Nom} — {Montants.Texte(document.NetAPayer)}" + (totalPaye > 0 ? $", payé {Montants.Texte(totalPaye)}" : ""));
        foreach (var (action, details) in auditsSupplementaires)
            await audit.EnregistrerAsync(action, "Document", document.Id.ToString(), $"{document.Numero} : {details}");
        return Resultat<int>.Succes(document.Id);
    }

    /// <summary>
    /// Saisie pré-remplie pour convertir un document (devis → ticket / BL / facture, proforma → BL / facture) :
    /// mêmes lignes et prix, à valider ensuite.
    /// </summary>
    public async Task<Resultat<DocumentSaisie>> PreparerConversionAsync(int origineId, TypeDocument cible)
    {
        if (!TypesDocument.EstVente(cible) && cible != TypeDocument.CommandeClient)
            return Resultat<DocumentSaisie>.Echec("On convertit vers un ticket, un BL, une facture ou une commande.");
        await using var db = await fabrique.CreateDbContextAsync();
        var origine = await db.Documents.AsNoTracking().Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == origineId);
        if (origine is null || origine.Statut != StatutDocument.Valide) return Resultat<DocumentSaisie>.Echec("Document introuvable ou non validé.");
        if (!TypesDocument.EstOffre(origine.Type))
            return Resultat<DocumentSaisie>.Echec("Seuls les devis, proformas et commandes se convertissent. Pour facturer des tickets ou des BL, utilisez « Facturer ».");
        if (origine.Type == cible) return Resultat<DocumentSaisie>.Echec("Le document est déjà de ce type.");
        return Resultat<DocumentSaisie>.Succes(new DocumentSaisie
        {
            Type = cible, ClientId = origine.ClientId, VehiculeClientId = origine.VehiculeClientId, OrigineId = origine.Id,
            Note = origine.Note,
            Lignes = origine.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneSaisie(l.ArticleId, l.Quantite, l.PrixUnitaire, l.RemisePct,
                l.Designation, AnciennePieceRendue: l.ConsigneUnitaire == 0)).ToList(),
        });
    }

    /// <summary>
    /// Facture des tickets ou des BL déjà validés du même client (facture sur ticket, facture récapitulative) :
    /// pas de nouveau mouvement de stock ni de nouvelle dette — ils ont déjà été comptés. Chacun n'est facturé qu'une fois.
    /// </summary>
    public async Task<Resultat<int>> FacturerAsync(IReadOnlyList<int> sourceIds, string? note = null)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int>.Echec(Refus);
        if (sourceIds.Count == 0) return Resultat<int>.Echec("Choisissez au moins un ticket ou un BL.");
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var sources = await db.Documents.Include(d => d.Lignes).Where(d => sourceIds.Contains(d.Id)).ToListAsync();
        if (sources.Count != sourceIds.Distinct().Count()) return Resultat<int>.Echec("Un des documents n'existe plus.");
        if (sources.Any(s => s.Statut != StatutDocument.Valide || s.Type is not (TypeDocument.Ticket or TypeDocument.BonLivraison)))
            return Resultat<int>.Echec("Seuls des tickets et des BL validés peuvent être facturés.");
        if (sources.FirstOrDefault(s => s.FactureId is not null) is { } dejaFacture)
            return Resultat<int>.Echec($"{dejaFacture.Numero} est déjà facturé.");
        if (sources.Select(s => s.ClientId).Distinct().Count() > 1) return Resultat<int>.Echec("Les documents doivent être du même client.");
        var client = await db.Clients.SingleAsync(c => c.Id == sources[0].ClientId);
        if (client.EstComptoir && sources.Count > 1) return Resultat<int>.Echec("Pour le client comptoir, on facture un ticket à la fois (facture sur ticket).");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var ordonnees = sources.OrderBy(s => s.DateUtc).ThenBy(s => s.Id).ToList();
        var facture = new Document
        {
            Type = TypeDocument.Facture, Statut = StatutDocument.Valide, CreeLeUtc = maintenant, DateUtc = maintenant, ClientId = client.Id,
            ClientNom = client.Nom, ClientAdresse = string.Join(", ", new[] { client.Adresse, client.Ville }.Where(x => !string.IsNullOrWhiteSpace(x))),
            ClientIdentifiants = Identifiants(client), UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
            SensSolde = 0, MouvementeStock = false, OrigineId = ordonnees.Count == 1 ? ordonnees[0].Id : null,
            TotalBrut = ordonnees.Sum(s => s.TotalBrut), TotalRemise = ordonnees.Sum(s => s.TotalRemise),
            TotalConsigne = ordonnees.Sum(s => s.TotalConsigne), NetAPayer = ordonnees.Sum(s => s.NetAPayer),
            Note = Outils.Nettoyer(note) ?? (ordonnees.Count == 1 && ordonnees[0].Type == TypeDocument.Ticket
                ? $"Facture établie sur ticket n° {ordonnees[0].Numero}"
                : $"Facture récapitulative des {(ordonnees.All(o => o.Type == TypeDocument.BonLivraison) ? "BL" : "documents")} : {string.Join(", ", ordonnees.Select(o => o.Numero))}"),
        };
        var ordre = 0;
        foreach (var l in ordonnees.SelectMany(s => s.Lignes.OrderBy(l => l.Ordre)))
            facture.Lignes.Add(new LigneDocument
            {
                Ordre = ordre++, ArticleId = l.ArticleId, Code = l.Code, Designation = l.Designation, Reference = l.Reference,
                Emplacement = l.Emplacement, Quantite = l.Quantite, PrixUnitaire = l.PrixUnitaire, RemisePct = l.RemisePct,
                ConsigneUnitaire = l.ConsigneUnitaire, CoutUnitaire = l.CoutUnitaire, Total = l.Total,
            });
        facture.Numero = await NumerotationService.PrendreAsync(db, TypesDocument.Prefixe(TypeDocument.Facture), maintenant.Year);
        db.Documents.Add(facture);
        await db.SaveChangesAsync();
        foreach (var s in sources) s.FactureId = facture.Id;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        await audit.EnregistrerAsync(AuditActions.DocumentValide, "Document", facture.Id.ToString(),
            $"{facture.Numero} — {client.Nom} — {Montants.Texte(facture.NetAPayer)} ({facture.Note})");
        return Resultat<int>.Succes(facture.Id);
    }

    /// <summary>
    /// Avoir sur un ticket, un BL ou une facture : lignes retournées (remises en rayon ou en quarantaine si défectueuses).
    /// Le montant reste au crédit du client, ou lui est rendu en espèces (droit « ventes.rembourser_especes »).
    /// </summary>
    public async Task<Resultat<int>> CreerAvoirAsync(int origineId, IReadOnlyList<LigneSaisie> lignesRetournees, bool rembourserEspeces, string? motif)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int>.Echec(Refus);
        if (rembourserEspeces && !session.Peut(Permissions.RembourserEspeces))
            return Resultat<int>.Echec("Vous n'avez pas le droit de rembourser en espèces : l'avoir peut rester au crédit du client.");
        if (string.IsNullOrWhiteSpace(motif)) return Resultat<int>.Echec("Indiquez le motif de l'avoir (erreur de référence, pièce défectueuse…).");
        var demandes = lignesRetournees.Where(l => l.Quantite > 0).ToList();
        if (demandes.Count == 0) return Resultat<int>.Echec("Indiquez la quantité retournée d'au moins une ligne.");

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var origine = await db.Documents.Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == origineId);
        if (origine is null || origine.Statut != StatutDocument.Valide || !(TypesDocument.EstVente(origine.Type) || origine.Type == TypeDocument.FactureAcompte))
            return Resultat<int>.Echec("Un avoir se fait sur un ticket, un BL, une facture ou une facture d'acompte validés.");
        if (origine.Type == TypeDocument.FactureAcompte && origine.FactureId is not null)
            return Resultat<int>.Echec("Cet acompte est déjà déduit d'une facture : faites l'avoir sur cette facture.");
        var client = await db.Clients.SingleAsync(c => c.Id == origine.ClientId);
        var dejaRetourne = await QuantitesRetourneesAsync(db, origine.Lignes.Select(l => l.Id).ToList());

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var avoir = new Document
        {
            Type = TypeDocument.Avoir, Statut = StatutDocument.Valide, CreeLeUtc = maintenant, DateUtc = maintenant, ClientId = client.Id,
            ClientNom = origine.ClientNom, ClientAdresse = origine.ClientAdresse, ClientIdentifiants = origine.ClientIdentifiants,
            UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur, OrigineId = origine.Id,
            SensSolde = -1, Note = $"Avoir sur {Libelles.Document(origine.Type).ToLowerInvariant()} n° {origine.Numero} — {motif.Trim()}",
        };
        var ordre = 0;
        foreach (var demande in demandes)
        {
            var ligne = origine.Lignes.SingleOrDefault(l => l.Id == demande.LigneOrigineId);
            if (ligne is null) return Resultat<int>.Echec("Une ligne retournée n'appartient pas à ce document.");
            var disponible = ligne.Quantite - dejaRetourne.GetValueOrDefault(ligne.Id);
            if (demande.Quantite > disponible)
                return Resultat<int>.Echec($"{ligne.Code} : on ne peut pas retourner plus que {disponible:0.###} (vendu {ligne.Quantite:0.###}, déjà retourné {dejaRetourne.GetValueOrDefault(ligne.Id):0.###}).");
            avoir.Lignes.Add(new LigneDocument
            {
                Ordre = ordre++, ArticleId = ligne.ArticleId, Code = ligne.Code, Designation = ligne.Designation, Reference = ligne.Reference,
                Emplacement = ligne.Emplacement, Quantite = demande.Quantite, PrixUnitaire = ligne.PrixUnitaire, RemisePct = ligne.RemisePct,
                CoutUnitaire = ligne.CoutUnitaire, Total = Montants.TotalLigne(demande.Quantite, ligne.PrixUnitaire, ligne.RemisePct),
                RetourEnStock = demande.RetourEnStock, LigneOrigineId = ligne.Id,
            });
        }
        Totaliser(avoir);
        avoir.MouvementeStock = avoir.Lignes.Any(l => l.RetourEnStock && l.ArticleId is not null);

        int? sessionId = null;
        if (rembourserEspeces)
        {
            var caisse = await CaisseService.SessionOuverte(db, session.UtilisateurId!.Value);
            if (caisse is null) return Resultat<int>.Echec("Ouvrez d'abord votre caisse pour rembourser en espèces.");
            sessionId = caisse.Id;
        }

        avoir.Numero = await NumerotationService.PrendreAsync(db, TypesDocument.Prefixe(TypeDocument.Avoir), maintenant.Year);
        db.Documents.Add(avoir);
        await db.SaveChangesAsync();

        var articles = await ArticlesAsync(db, avoir.Lignes);
        foreach (var l in avoir.Lignes.Where(l => l.ArticleId is not null && l.RetourEnStock))
            StockService.Appliquer(db, articles[l.ArticleId!.Value], l.Quantite, TypeMouvement.RetourClient, l.CoutUnitaire,
                $"Retour {client.Nom}", avoir.Numero, session, maintenant);
        if (rembourserEspeces)
            await AjouterReglementAsync(db, client.Id, -1, new PaiementSaisie(ModePaiement.Especes, avoir.NetAPayer), sessionId, [(avoir, avoir.NetAPayer)], maintenant);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.DocumentValide, "Document", avoir.Id.ToString(),
            $"{avoir.Numero} — {client.Nom} — {Montants.Texte(avoir.NetAPayer)} ({avoir.Note})");
        if (rembourserEspeces)
            await audit.EnregistrerAsync(AuditActions.RemboursementEspeces, "Document", avoir.Id.ToString(), $"{avoir.Numero} : {Montants.Texte(avoir.NetAPayer)}");
        return Resultat<int>.Succes(avoir.Id);
    }

    /// <summary>
    /// Facture d'acompte (docs/08 §3.7) sur une commande, un devis ou une proforma validé : une ligne « Acompte sur … »,
    /// numérotée FAC, payée en général tout de suite. La facture finale tirée de la commande la déduit.
    /// </summary>
    public async Task<Resultat<int>> CreerAcompteAsync(int origineId, decimal montant, IReadOnlyList<PaiementSaisie>? paiements = null, string? note = null)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int>.Echec(Refus);
        if (montant <= 0) return Resultat<int>.Echec("Le montant de l'acompte doit être positif.");
        await using (var db = await fabrique.CreateDbContextAsync())
        {
            var origine = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == origineId);
            if (origine is null || origine.Statut != StatutDocument.Valide || !TypesDocument.EstOffre(origine.Type))
                return Resultat<int>.Echec("Un acompte se prend sur une commande, un devis ou une proforma validé.");
            var deja = await db.Documents.Where(a => a.Type == TypeDocument.FactureAcompte && a.Statut == StatutDocument.Valide && a.OrigineId == origineId)
                .Select(a => a.NetAPayer).ToListAsync();
            if (deja.Sum() + montant > origine.NetAPayer)
                return Resultat<int>.Echec($"Les acomptes ({Montants.Texte(deja.Sum() + montant)}) dépasseraient le montant de {origine.Numero} ({Montants.Texte(origine.NetAPayer)}).");
            return await ValiderAsync(new DocumentSaisie
            {
                Type = TypeDocument.FactureAcompte, ClientId = origine.ClientId, VehiculeClientId = origine.VehiculeClientId, OrigineId = origine.Id, Note = note,
                Lignes = [new LigneSaisie(null, 1, montant, 0, $"Acompte sur {Libelles.Document(origine.Type).ToLowerInvariant()} n° {origine.Numero}")],
            }, paiements);
        }
    }

    /// <summary>Saisie pré-remplie pour rectifier une facture (non payée) : mêmes client et lignes, à corriger puis valider.</summary>
    public async Task<Resultat<DocumentSaisie>> PreparerRectificationAsync(int factureId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var f = await db.Documents.AsNoTracking().Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == factureId);
        if (f is null || f.Type != TypeDocument.Facture || f.Statut != StatutDocument.Valide) return Resultat<DocumentSaisie>.Echec("Seule une facture validée se rectifie.");
        if (!f.MouvementeStock) return Resultat<DocumentSaisie>.Echec("Cette facture reprend des tickets ou des BL : corrigez-la par un avoir.");
        if (await db.AffectationsReglements.AnyAsync(a => a.DocumentId == factureId)) return Resultat<DocumentSaisie>.Echec("Cette facture a déjà reçu un paiement : faites un avoir.");
        return Resultat<DocumentSaisie>.Succes(new DocumentSaisie
        {
            Type = TypeDocument.Facture, ClientId = f.ClientId, VehiculeClientId = f.VehiculeClientId, RectifieId = f.Id, DateEcheanceUtc = f.DateEcheanceUtc,
            Lignes = f.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneSaisie(l.ArticleId, l.Quantite, l.PrixUnitaire, l.RemisePct, l.Designation,
                AnciennePieceRendue: l.ConsigneUnitaire == 0)).ToList(),
        });
    }

    /// <summary>
    /// Saisie qui reprend une facture (même client, mêmes lignes et prix), sans lien avec elle : pour refaire une facture
    /// déjà payée, annulée d'abord par un avoir.
    /// </summary>
    public async Task<Resultat<DocumentSaisie>> PreparerCopieAsync(int factureId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var f = await db.Documents.AsNoTracking().Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == factureId);
        if (f is null || f.Type != TypeDocument.Facture) return Resultat<DocumentSaisie>.Echec("Facture introuvable.");
        return Resultat<DocumentSaisie>.Succes(new DocumentSaisie
        {
            Type = TypeDocument.Facture, ClientId = f.ClientId, VehiculeClientId = f.VehiculeClientId, DateEcheanceUtc = f.DateEcheanceUtc, Note = f.Note,
            Lignes = f.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneSaisie(l.ArticleId, l.Quantite, l.PrixUnitaire, l.RemisePct, l.Designation,
                AnciennePieceRendue: l.ConsigneUnitaire == 0)).ToList(),
        });
    }

    /// <summary>Abandonne un devis ou une proforma validé (sans effet sur stock et solde).</summary>
    public async Task<Resultat> AnnulerOffreAsync(int id, string? motif)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat.Echec(Refus);
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.Documents.SingleOrDefaultAsync(x => x.Id == id);
        if (d is null) return Resultat.Echec("Document introuvable.");
        if (!TypesDocument.EstOffre(d.Type)) return Resultat.Echec("Seuls les devis, proformas et commandes s'annulent ; une vente se corrige par un avoir.");
        if (await db.Documents.AnyAsync(a => a.Type == TypeDocument.FactureAcompte && a.Statut == StatutDocument.Valide && a.OrigineId == id && a.FactureId == null
                && !db.Documents.Any(av => av.Type == TypeDocument.Avoir && av.OrigineId == a.Id && av.Statut == StatutDocument.Valide)))
            return Resultat.Echec("Cette commande a un acompte : faites d'abord un avoir sur la facture d'acompte (remboursement).");
        if (d.Statut != StatutDocument.Valide) return Resultat.Echec("Ce document n'est pas validé.");
        d.Statut = StatutDocument.Annule;
        d.Note = string.Join(" — ", new[] { d.Note, $"Annulé : {motif}" }.Where(x => !string.IsNullOrWhiteSpace(x)));
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.DocumentAnnule, "Document", id.ToString(), $"{d.Numero} : {motif}");
        return Resultat.Succes;
    }

    // ---------- Consignes ----------

    public async Task<IReadOnlyList<ConsigneResume>> ListerConsignesAsync(int? clientId = null, bool ouvertesSeulement = true)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Consignes.AsNoTracking();
        if (clientId is not null) requete = requete.Where(c => c.ClientId == clientId);
        if (ouvertesSeulement) requete = requete.Where(c => c.Statut == StatutConsigne.Ouverte);
        return await requete.OrderByDescending(c => c.Id)
            .Select(c => new ConsigneResume(c.Id, c.ClientId, c.Document.ClientNom, c.ArticleId, c.Article.Code, c.Article.Designation,
                c.Document.Numero ?? "", c.Document.DateUtc ?? c.Document.CreeLeUtc, c.Quantite, c.Montant, c.Statut, c.MontantRembourse))
            .ToListAsync();
    }

    /// <summary>
    /// Retour de l'ancienne pièce d'une consigne (docs/08 §3.11) : montant rendu selon l'état (tout, une partie ou rien si refusée).
    /// Rendu au crédit du client ou en espèces. Une consigne refusée devient « perdue ».
    /// </summary>
    public async Task<Resultat<int?>> RetournerConsigneAsync(int consigneId, decimal montantRendu, bool rembourserEspeces, string? etatPiece)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int?>.Echec(Refus);
        if (rembourserEspeces && !session.Peut(Permissions.RembourserEspeces))
            return Resultat<int?>.Echec("Vous n'avez pas le droit de rembourser en espèces : le montant peut rester au crédit du client.");
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var consigne = await db.Consignes.Include(c => c.Article).Include(c => c.Document).SingleOrDefaultAsync(c => c.Id == consigneId);
        if (consigne is null) return Resultat<int?>.Echec("Consigne introuvable.");
        if (consigne.Statut != StatutConsigne.Ouverte) return Resultat<int?>.Echec("Cette consigne est déjà réglée.");
        if (montantRendu < 0 || montantRendu > consigne.Montant)
            return Resultat<int?>.Echec($"Le montant rendu va de 0 à {Montants.Texte(consigne.Montant)}.");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var client = await db.Clients.SingleAsync(c => c.Id == consigne.ClientId);
        consigne.DateRetourUtc = maintenant;
        consigne.MontantRembourse = montantRendu;
        consigne.Statut = montantRendu > 0 ? StatutConsigne.Retournee : StatutConsigne.Perdue;
        Document? retour = null;
        if (montantRendu > 0)
        {
            int? sessionId = null;
            if (rembourserEspeces)
            {
                var caisse = await CaisseService.SessionOuverte(db, session.UtilisateurId!.Value);
                if (caisse is null) return Resultat<int?>.Echec("Ouvrez d'abord votre caisse pour rembourser en espèces.");
                sessionId = caisse.Id;
            }
            retour = new Document
            {
                Type = TypeDocument.RetourConsigne, Statut = StatutDocument.Valide, CreeLeUtc = maintenant, DateUtc = maintenant,
                ClientId = client.Id, ClientNom = client.Nom, UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
                OrigineId = consigne.DocumentId, SensSolde = -1, NetAPayer = montantRendu, TotalBrut = montantRendu,
                Note = $"Retour de l'ancienne pièce {consigne.Article.Code} (vente {consigne.Document.Numero}) — état : {Outils.Nettoyer(etatPiece) ?? "bon"}. Pièce rangée en zone Consignes.",
                Numero = await NumerotationService.PrendreAsync(db, TypesDocument.Prefixe(TypeDocument.RetourConsigne), maintenant.Year),
                Lignes =
                [
                    new LigneDocument
                    {
                        ArticleId = consigne.ArticleId, Code = consigne.Article.Code, Designation = $"Consigne {consigne.Article.Designation}",
                        Quantite = consigne.Quantite, PrixUnitaire = consigne.Quantite == 0 ? montantRendu : Math.Round(montantRendu / consigne.Quantite, 2),
                        Total = montantRendu, RetourEnStock = false,
                    },
                ],
            };
            db.Documents.Add(retour);
            await db.SaveChangesAsync();
            consigne.RetourDocumentId = retour.Id;
            if (rembourserEspeces)
                await AjouterReglementAsync(db, client.Id, -1, new PaiementSaisie(ModePaiement.Especes, montantRendu), sessionId, [(retour, montantRendu)], maintenant);
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.EnregistrerAsync(AuditActions.ConsigneRetournee, "Consigne", consigne.Id.ToString(),
            $"{consigne.Article.Code} ({client.Nom}) : rendu {Montants.Texte(montantRendu)} sur {Montants.Texte(consigne.Montant)}" + (rembourserEspeces ? " en espèces" : ""));
        return Resultat<int?>.Succes(retour?.Id);
    }

    // ---------- Lecture ----------

    public async Task<IReadOnlyList<DocumentResume>> ListerAsync(FiltreDocuments filtre)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Documents.AsNoTracking();
        if (filtre.Type is { } type) requete = requete.Where(d => d.Type == type);
        if (filtre.ClientId is { } client) requete = requete.Where(d => d.ClientId == client);
        if (filtre.Statut is { } statut) requete = requete.Where(d => d.Statut == statut);
        else requete = requete.Where(d => d.Statut == StatutDocument.Valide || d.Statut == StatutDocument.Annule);
        if (filtre.DuUtc is not null) requete = requete.Where(d => (d.DateUtc ?? d.CreeLeUtc) >= filtre.DuUtc);
        if (filtre.AuUtc is not null) requete = requete.Where(d => (d.DateUtc ?? d.CreeLeUtc) < filtre.AuUtc);
        if (filtre.NonFacturesSeulement) requete = requete.Where(d => d.FactureId == null);
        if (!string.IsNullOrWhiteSpace(filtre.Texte))
        {
            var t = filtre.Texte.Trim();
            var nom = Normalisation.Texte(t);
            requete = requete.Where(d => (d.Numero != null && d.Numero.Contains(t.ToUpper())) || d.Client.NomRecherche.Contains(nom));
        }
        var lignes = await requete
            .OrderByDescending(d => d.DateUtc ?? d.CreeLeUtc).ThenByDescending(d => d.Id)
            .Take(filtre.Maximum)
            .Select(d => new
            {
                d.Id, d.Type, d.Statut, d.Numero, d.DateUtc, d.CreeLeUtc, d.ClientId,
                ClientNom = d.ClientNom != "" ? d.ClientNom : d.Client.Nom, d.NetAPayer, d.SensSolde, d.FactureId, d.NomUtilisateur,
            })
            .ToListAsync();
        var payes = await ComptesClients.PayesAsync(db, lignes.Select(l => l.Id).ToList());
        var factureIds = lignes.Where(l => l.FactureId is not null).Select(l => l.FactureId!.Value).Distinct().ToList();
        var numerosFactures = await db.Documents.AsNoTracking().Where(d => factureIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Numero);
        var resultat = lignes.Select(l => new DocumentResume(l.Id, l.Type, l.Statut, l.Numero, l.DateUtc, l.CreeLeUtc, l.ClientId, l.ClientNom,
            l.NetAPayer, payes.GetValueOrDefault(l.Id), l.SensSolde, l.FactureId is { } f ? numerosFactures.GetValueOrDefault(f) : null, l.NomUtilisateur)).ToList();
        if (filtre.NonPayesSeulement) resultat = resultat.Where(r => r.SensSolde > 0 && r.Reste > 0).ToList();
        return resultat;
    }

    public async Task<DocumentDetail?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.Documents.AsNoTracking().Include(x => x.Lignes).Include(x => x.Client).AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id);
        if (d is null) return null;
        var retourne = await QuantitesRetourneesAsync(db, d.Lignes.Select(l => l.Id).ToList());
        var paiements = await db.AffectationsReglements.AsNoTracking().Where(a => a.DocumentId == id)
            .Join(db.Reglements, a => a.ReglementId, r => r.Id, (a, r) => new PaiementDetail(r.Numero, r.DateUtc, r.Mode, a.Montant, r.Sens, r.NumeroCheque, r.Banque))
            .ToListAsync();
        var origine = d.OrigineId is { } o ? await db.Documents.AsNoTracking().Where(x => x.Id == o).Select(x => x.Numero).SingleOrDefaultAsync() : null;
        var facture = d.FactureId is { } f ? await db.Documents.AsNoTracking().Where(x => x.Id == f).Select(x => x.Numero).SingleOrDefaultAsync() : null;
        var repris = await db.Documents.AsNoTracking().Where(x => x.FactureId == id).OrderBy(x => x.DateUtc).Select(x => x.Numero ?? "").ToListAsync();
        VehiculeSaisie? vehicule = null;
        if (d.VehiculeClientId is { } v)
            vehicule = await db.VehiculesClients.AsNoTracking().Where(x => x.Id == v)
                .Select(x => new VehiculeSaisie(x.ModeleVehiculeId, x.Immatriculation, x.Vin, x.NumeroParc, x.Annee, x.Moteur, x.Notes,
                    x.ModeleVehicule != null ? x.ModeleVehicule.MarqueVehicule.Nom + " " + x.ModeleVehicule.Nom : null))
                .SingleOrDefaultAsync();

        var deduits = await db.Documents.AsNoTracking().Where(a => a.Type == TypeDocument.FactureAcompte && a.FactureId == id).Select(a => a.Numero ?? "").ToListAsync();
        var verses = TypesDocument.EstOffre(d.Type)
            ? await db.Documents.AsNoTracking().Where(a => a.Type == TypeDocument.FactureAcompte && a.Statut == StatutDocument.Valide && a.OrigineId == id).ToListAsync()
            : [];
        return new DocumentDetail(d.Id, d.Type, d.Statut, d.Numero, d.DateUtc, d.ClientId,
            d.ClientNom != "" ? d.ClientNom : d.Client.Nom, d.ClientAdresse, d.ClientIdentifiants, d.Client.EstComptoir, d.NomUtilisateur, d.Chiffre,
            d.DateValiditeUtc, d.DateEcheanceUtc, d.Note, origine, facture, repris, d.TotalBrut, d.TotalRemise, d.TotalConsigne, d.NetAPayer,
            d.SensSolde, paiements.Sum(p => p.Sens * p.Montant),
            d.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneDetail(l.Id, l.ArticleId, l.Code, l.Designation, l.Reference, l.Emplacement,
                l.Quantite, l.PrixUnitaire, l.RemisePct, l.ConsigneUnitaire, l.Total, retourne.GetValueOrDefault(l.Id), l.RetourEnStock)).ToList(),
            paiements, d.NombreImpressions, vehicule, d.ModeleVersionId, d.Client.Code, d.TotalAcomptes,
            deduits.Count > 0 ? deduits : verses.Select(a => a.Numero ?? "").ToList(), verses.Sum(a => a.NetAPayer));
    }

    /// <summary>Compte une impression (la 2e et les suivantes s'impriment « DUPLICATA »). Renvoie le nombre d'impressions avant celle-ci.</summary>
    /// <param name="modeleVersionId">Version du modèle A4 imprimée : gardée à la première impression pour les réimpressions.</param>
    public async Task<int> NoterImpressionAsync(int id, int? modeleVersionId = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var d = await db.Documents.SingleOrDefaultAsync(x => x.Id == id);
        if (d is null) return 0;
        var avant = d.NombreImpressions;
        d.NombreImpressions++;
        d.ModeleVersionId ??= modeleVersionId;
        await db.SaveChangesAsync();
        return avant;
    }

    // ---------- Interne ----------

    /// <summary>Crée ou met à jour le document (brouillon) à partir de la saisie : lignes, prix, totaux.</summary>
    private async Task<Resultat<Document>> PreparerAsync(TruckPartsDbContext db, DocumentSaisie saisie, bool brouillon)
    {
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == saisie.ClientId);
        if (client is null) return Resultat<Document>.Echec("Choisissez le client.");
        var lignes = saisie.Lignes.Where(l => l.ArticleId is not null || !string.IsNullOrWhiteSpace(l.Designation)).ToList();
        if (lignes.Count == 0 && !brouillon) return Resultat<Document>.Echec("Ajoutez au moins une ligne.");
        if (lignes.Any(l => l.Quantite <= 0)) return Resultat<Document>.Echec("Chaque quantité doit être positive.");
        if (lignes.Any(l => l.PrixUnitaire < 0)) return Resultat<Document>.Echec("Un prix ne peut pas être négatif.");
        if (lignes.Any(l => l.RemisePct is < 0 or > 100)) return Resultat<Document>.Echec("La remise est un pourcentage de 0 à 100.");
        if (saisie.VehiculeClientId is { } vehicule && !await db.VehiculesClients.AnyAsync(v => v.Id == vehicule && v.ClientId == client.Id))
            return Resultat<Document>.Echec("Ce camion n'appartient pas au client.");

        Document document;
        if (saisie.Id is { } id)
        {
            var existant = await db.Documents.Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == id);
            if (existant is null) return Resultat<Document>.Echec("Ce brouillon n'existe plus (déjà validé ou supprimé par un collègue ?).");
            if (existant.Statut is not (StatutDocument.Brouillon or StatutDocument.EnAttente))
                return Resultat<Document>.Echec("Ce document est déjà validé.");
            document = existant;
            document.Lignes.Clear();
        }
        else
        {
            document = new Document { CreeLeUtc = horloge.GetUtcNow().UtcDateTime };
            db.Documents.Add(document);
        }

        document.Type = saisie.Type;
        document.ClientId = client.Id;
        document.ClientNom = client.Nom;
        document.VehiculeClientId = saisie.VehiculeClientId;
        document.UtilisateurId = session.UtilisateurId;
        document.NomUtilisateur = session.NomUtilisateur;
        document.Chiffre = saisie.Type != TypeDocument.BonLivraison || saisie.Chiffre;
        document.DateValiditeUtc = saisie.DateValiditeUtc;
        document.DateEcheanceUtc = saisie.DateEcheanceUtc;
        document.Note = Outils.Nettoyer(saisie.Note);
        document.OrigineId = saisie.OrigineId;

        var articles = await ArticlesAsync(db, lignes.Where(l => l.ArticleId is not null).Select(l => l.ArticleId!.Value));
        var ordre = 0;
        foreach (var l in lignes)
        {
            Article? article = null;
            if (l.ArticleId is { } articleId && !articles.TryGetValue(articleId, out article))
                return Resultat<Document>.Echec("Un des articles n'existe plus.");
            if (article is { Actif: false } && !brouillon) return Resultat<Document>.Echec($"L'article {article.Code} est désactivé.");
            var prix = l.PrixUnitaire ?? (article is null ? 0 : ClientService.PrixPourNiveau(article, client.NiveauPrix));
            var remise = l.RemisePct ?? client.RemisePct;
            var consigne = article is not null && !l.AnciennePieceRendue ? ConsigneDe(article) : 0;
            document.Lignes.Add(new LigneDocument
            {
                Ordre = ordre++,
                ArticleId = article?.Id,
                Code = article?.Code ?? "",
                Designation = Outils.Nettoyer(l.Designation) ?? article?.Designation ?? "",
                Reference = article?.References.Where(r => r.Type == TypeReference.OE).OrderBy(r => r.Id).Select(r => r.Numero).FirstOrDefault(),
                Emplacement = article?.Emplacements.FirstOrDefault(e => e.Principal)?.Emplacement.Code,
                Quantite = l.Quantite,
                PrixUnitaire = prix,
                RemisePct = remise,
                ConsigneUnitaire = consigne,
                CoutUnitaire = article is null ? 0 : Cout(article),
                Total = Montants.TotalLigne(l.Quantite, prix, remise),
            });
        }
        Totaliser(document);
        return Resultat<Document>.Succes(document);
    }

    private static void Totaliser(Document d)
    {
        d.TotalBrut = d.Lignes.Sum(l => Math.Round(l.Quantite * l.PrixUnitaire, 2, MidpointRounding.AwayFromZero));
        var totalLignes = d.Lignes.Sum(l => l.Total);
        d.TotalRemise = d.TotalBrut - totalLignes;
        d.TotalConsigne = d.Lignes.Sum(l => Math.Round(l.Quantite * l.ConsigneUnitaire, 2, MidpointRounding.AwayFromZero));
        d.NetAPayer = totalLignes + d.TotalConsigne;
    }

    private static async Task<Dictionary<int, Article>> ArticlesAsync(TruckPartsDbContext db, IEnumerable<LigneDocument> lignes) =>
        await ArticlesAsync(db, lignes.Where(l => l.ArticleId is not null).Select(l => l.ArticleId!.Value));

    private static async Task<Dictionary<int, Article>> ArticlesAsync(TruckPartsDbContext db, IEnumerable<int> ids)
    {
        var liste = ids.Distinct().ToList();
        return await db.Articles.Include(a => a.References).Include(a => a.Emplacements).ThenInclude(e => e.Emplacement)
            .AsSplitQuery().Where(a => liste.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
    }

    private static async Task<Dictionary<int, decimal>> QuantitesRetourneesAsync(TruckPartsDbContext db, List<int> ligneIds)
    {
        var retours = await db.LignesDocuments.AsNoTracking()
            .Where(l => l.LigneOrigineId != null && ligneIds.Contains(l.LigneOrigineId.Value))
            .Join(db.Documents.Where(d => d.Type == TypeDocument.Avoir && d.Statut == StatutDocument.Valide), l => l.DocumentId, d => d.Id, (l, d) => new { l.LigneOrigineId, l.Quantite })
            .ToListAsync();
        return retours.GroupBy(r => r.LigneOrigineId!.Value).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantite));
    }

    private async Task AjouterReglementAsync(
        TruckPartsDbContext db, int clientId, int sens, PaiementSaisie p, int? sessionId,
        IReadOnlyList<(Document Document, decimal Montant)> affectations, DateTime maintenant)
    {
        var reglement = new Reglement
        {
            Numero = await NumerotationService.PrendreAsync(db, TypesDocument.PrefixeReglement, maintenant.Year),
            DateUtc = maintenant, ClientId = clientId, Sens = sens, Mode = p.Mode, Montant = p.Montant,
            NumeroCheque = Outils.Nettoyer(p.NumeroCheque), Banque = Outils.Nettoyer(p.Banque), DateEcheanceUtc = p.DateEcheanceUtc,
            SessionCaisseId = p.Mode == ModePaiement.Especes ? sessionId : null,
            UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
        };
        reglement.Affectations.AddRange(affectations.Select(a => new AffectationReglement { DocumentId = a.Document.Id, Montant = a.Montant }));
        db.Reglements.Add(reglement);
    }

    internal static string? Identifiants(Client c)
    {
        var parties = new[] { ("RC", c.Rc), ("NIF", c.Nif), ("NIS", c.Nis), ("AI", c.Ai) }
            .Where(p => !string.IsNullOrWhiteSpace(p.Item2)).Select(p => $"{p.Item1} {p.Item2}").ToList();
        return parties.Count == 0 ? null : string.Join(" · ", parties);
    }

    private static decimal ConsigneDe(Article a) => a.Etat == EtatArticle.EchangeStandard ? a.MontantConsigne : 0;

    private static decimal Cout(Article a) => a.Pmp > 0 ? a.Pmp : a.PrixAchatDernier;
}
