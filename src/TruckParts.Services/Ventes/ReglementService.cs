using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Ventes;

public sealed record ReglementResume(
    int Id, string Numero, DateTime DateUtc, int ClientId, string ClientNom, int Sens, ModePaiement Mode, decimal Montant,
    string? NumeroCheque, string? Banque, DateTime? DateEcheanceUtc, string NomUtilisateur, string Documents)
{
    public string ModeLibelle => Libelles.Mode(Mode);
    public string SensLibelle => Sens > 0 ? "Encaissement" : "Remboursement";
}

/// <summary>Une ligne du relevé de compte : une pièce (document ou règlement) avec son débit, son crédit et le solde après.</summary>
public sealed record LigneReleve(DateTime DateUtc, string Piece, string Libelle, decimal Debit, decimal Credit, decimal Solde);

/// <summary>Relevé de compte client (docs/08 §3.14) avec l'ancienneté des sommes dues.</summary>
public sealed record Releve(
    int ClientId, string ClientNom, DateTime? DuUtc, DateTime? AuUtc, decimal SoldeOuverture, IReadOnlyList<LigneReleve> Lignes,
    decimal SoldeCloture, decimal Du0a30, decimal Du31a60, decimal Du61a90, decimal DuPlus90);

/// <summary>Règlements clients (docs/03 M8) : paiement d'un ou plusieurs documents, partiel ou total ; relevé de compte.</summary>
public sealed class ReglementService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    public async Task<decimal> SoldeAsync(int clientId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await ComptesClients.SoldeAsync(db, clientId);
    }

    /// <summary>
    /// Encaisse un paiement d'un client. Sans affectation précisée, il paie ses documents les plus anciens d'abord ;
    /// le surplus éventuel reste au crédit du client (acompte).
    /// </summary>
    public async Task<Resultat<int>> EncaisserAsync(int clientId, PaiementSaisie paiement, IReadOnlyList<(int DocumentId, decimal Montant)>? affectations = null)
    {
        if (!session.Peut(Permissions.VentesVendre)) return Resultat<int>.Echec("Vous n'avez pas le droit d'encaisser.");
        if (paiement.Montant <= 0) return Resultat<int>.Echec("Le montant doit être positif.");
        if (paiement.Mode == ModePaiement.Cheque && string.IsNullOrWhiteSpace(paiement.NumeroCheque)) return Resultat<int>.Echec("Indiquez le numéro du chèque.");

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == clientId);
        if (client is null) return Resultat<int>.Echec("Client introuvable.");
        if (client.EstComptoir) return Resultat<int>.Echec("Le client comptoir n'a pas de compte : encaissez au moment de la vente.");

        int? sessionId = null;
        if (paiement.Mode == ModePaiement.Especes)
        {
            var caisse = await CaisseService.SessionOuverte(db, session.UtilisateurId!.Value);
            if (caisse is null) return Resultat<int>.Echec("Ouvrez d'abord votre caisse pour encaisser des espèces.");
            sessionId = caisse.Id;
        }

        var ouverts = await DocumentsOuvertsAsync(db, clientId);
        var lignes = new List<AffectationReglement>();
        if (affectations is not null)
        {
            foreach (var (documentId, montant) in affectations.Where(a => a.Montant > 0))
            {
                var doc = ouverts.FirstOrDefault(o => o.Id == documentId);
                if (doc is null) return Resultat<int>.Echec("Un des documents est déjà payé ou n'appartient pas au client.");
                if (montant > doc.Reste) return Resultat<int>.Echec($"{doc.Numero} : il ne reste que {Montants.Texte(doc.Reste)} à payer.");
                lignes.Add(new AffectationReglement { DocumentId = documentId, Montant = montant });
            }
            if (lignes.Sum(l => l.Montant) > paiement.Montant) return Resultat<int>.Echec("Les montants affectés dépassent le paiement.");
        }
        else
        {
            var restant = paiement.Montant;
            foreach (var doc in ouverts.OrderBy(o => o.DateUtc).ThenBy(o => o.Id))
            {
                if (restant <= 0) break;
                var part = Math.Min(restant, doc.Reste);
                lignes.Add(new AffectationReglement { DocumentId = doc.Id, Montant = part });
                restant -= part;
            }
        }

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var reglement = new Reglement
        {
            Numero = await NumerotationService.PrendreAsync(db, TypesDocument.PrefixeReglement, maintenant.Year),
            DateUtc = maintenant, ClientId = clientId, Sens = 1, Mode = paiement.Mode, Montant = paiement.Montant,
            NumeroCheque = Outils.Nettoyer(paiement.NumeroCheque), Banque = Outils.Nettoyer(paiement.Banque), DateEcheanceUtc = paiement.DateEcheanceUtc,
            SessionCaisseId = sessionId, UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur,
            Affectations = lignes,
        };
        db.Reglements.Add(reglement);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        var numeros = ouverts.Where(o => lignes.Any(l => l.DocumentId == o.Id)).Select(o => o.Numero);
        await audit.EnregistrerAsync(AuditActions.ReglementEnregistre, "Reglement", reglement.Id.ToString(),
            $"{reglement.Numero} — {client.Nom} — {Montants.Texte(paiement.Montant)} ({Libelles.Mode(paiement.Mode)}) : {string.Join(", ", numeros)}");
        return Resultat<int>.Succes(reglement.Id);
    }

    /// <summary>Documents du client qui restent à payer (ventes validées non soldées), du plus ancien au plus récent.</summary>
    public async Task<IReadOnlyList<DocumentResume>> DocumentsNonPayesAsync(int clientId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return (await DocumentsOuvertsAsync(db, clientId)).OrderBy(d => d.DateUtc).ToList();
    }

    public async Task<IReadOnlyList<ReglementResume>> ListerAsync(int? clientId, DateTime? duUtc, DateTime? auUtc, int maximum = 1000)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Reglements.AsNoTracking();
        if (clientId is not null) requete = requete.Where(r => r.ClientId == clientId);
        if (duUtc is not null) requete = requete.Where(r => r.DateUtc >= duUtc);
        if (auUtc is not null) requete = requete.Where(r => r.DateUtc < auUtc);
        var liste = await requete.OrderByDescending(r => r.DateUtc).ThenByDescending(r => r.Id).Take(maximum)
            .Select(r => new
            {
                r.Id, r.Numero, r.DateUtc, r.ClientId, ClientNom = r.Client.Nom, r.Sens, r.Mode, r.Montant, r.NumeroCheque, r.Banque,
                r.DateEcheanceUtc, r.NomUtilisateur, Documents = r.Affectations.Select(a => a.Document.Numero).ToList(),
            })
            .ToListAsync();
        return liste.Select(r => new ReglementResume(r.Id, r.Numero, r.DateUtc, r.ClientId, r.ClientNom, r.Sens, r.Mode, r.Montant,
            r.NumeroCheque, r.Banque, r.DateEcheanceUtc, r.NomUtilisateur, string.Join(", ", r.Documents))).ToList();
    }

    /// <summary>Relevé d'un client sur une période, avec le solde d'ouverture et l'ancienneté de ce qui reste dû.</summary>
    public async Task<Releve?> ReleveAsync(int clientId, DateTime? duUtc, DateTime? auUtc)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId);
        if (client is null) return null;

        var documents = await db.Documents.AsNoTracking()
            .Where(d => d.ClientId == clientId && d.Statut == StatutDocument.Valide && d.SensSolde != 0)
            .Select(d => new { d.Id, d.Type, d.Numero, DateUtc = d.DateUtc!.Value, d.SensSolde, d.NetAPayer }).ToListAsync();
        var reglements = await db.Reglements.AsNoTracking().Where(r => r.ClientId == clientId)
            .Select(r => new { r.Numero, r.DateUtc, r.Sens, r.Mode, r.Montant, r.NumeroCheque }).ToListAsync();

        var mouvements = documents.Select(d => (Date: d.DateUtc, Piece: d.Numero ?? "", Libelle: Libelles.Document(d.Type),
                Debit: d.SensSolde > 0 ? d.NetAPayer : 0m, Credit: d.SensSolde < 0 ? d.NetAPayer : 0m))
            .Concat(reglements.Select(r => (Date: r.DateUtc, Piece: r.Numero,
                Libelle: (r.Sens > 0 ? "Règlement " : "Remboursement ") + Libelles.Mode(r.Mode).ToLowerInvariant() + (r.NumeroCheque is null ? "" : $" n° {r.NumeroCheque}"),
                Debit: r.Sens < 0 ? r.Montant : 0m, Credit: r.Sens > 0 ? r.Montant : 0m)))
            .OrderBy(m => m.Date).ThenBy(m => m.Piece)
            .ToList();

        var solde = client.SoldeInitial + mouvements.Where(m => duUtc is not null && m.Date < duUtc).Sum(m => m.Debit - m.Credit);
        var ouverture = solde;
        var lignes = new List<LigneReleve>();
        foreach (var m in mouvements.Where(m => (duUtc is null || m.Date >= duUtc) && (auUtc is null || m.Date < auUtc)))
        {
            solde += m.Debit - m.Credit;
            lignes.Add(new LigneReleve(m.Date, m.Piece, m.Libelle, m.Debit, m.Credit, solde));
        }

        // Ancienneté : ce qui reste dû sur chaque vente, selon son âge (le solde initial compte comme le plus ancien).
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var ouverts = await DocumentsOuvertsAsync(db, clientId);
        decimal a30 = 0, a60 = 0, a90 = 0, plus90 = Math.Max(client.SoldeInitial, 0);
        foreach (var d in ouverts)
        {
            var jours = (maintenant - (d.DateUtc ?? maintenant)).TotalDays;
            if (jours <= 30) a30 += d.Reste;
            else if (jours <= 60) a60 += d.Reste;
            else if (jours <= 90) a90 += d.Reste;
            else plus90 += d.Reste;
        }
        return new Releve(clientId, client.Nom, duUtc, auUtc, ouverture, lignes, solde, a30, a60, a90, plus90);
    }

    internal static async Task<List<DocumentResume>> DocumentsOuvertsAsync(TruckPartsDbContext db, int clientId)
    {
        var docs = await db.Documents.AsNoTracking()
            .Where(d => d.ClientId == clientId && d.Statut == StatutDocument.Valide && d.SensSolde > 0)
            .Select(d => new { d.Id, d.Type, d.Statut, d.Numero, d.DateUtc, d.CreeLeUtc, d.ClientId, d.ClientNom, d.NetAPayer, d.SensSolde, d.NomUtilisateur })
            .ToListAsync();
        var payes = await ComptesClients.PayesAsync(db, docs.Select(d => d.Id).ToList());
        // Les avoirs non remboursés réduisent ce qui reste dû sur le document d'origine.
        var ids = docs.Select(d => d.Id).ToList();
        var avoirs = await db.Documents.AsNoTracking()
            .Where(a => a.Type == TypeDocument.Avoir && a.Statut == StatutDocument.Valide && a.OrigineId != null && ids.Contains(a.OrigineId.Value))
            .Select(a => new { a.Id, OrigineId = a.OrigineId!.Value, a.NetAPayer }).ToListAsync();
        var rembourses = await ComptesClients.PayesAsync(db, avoirs.Select(a => a.Id).ToList());
        var creditAvoirs = avoirs.GroupBy(a => a.OrigineId)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.NetAPayer + rembourses.GetValueOrDefault(a.Id)));

        return docs.Select(d => new DocumentResume(d.Id, d.Type, d.Statut, d.Numero, d.DateUtc, d.CreeLeUtc, d.ClientId, d.ClientNom,
                d.NetAPayer - creditAvoirs.GetValueOrDefault(d.Id), payes.GetValueOrDefault(d.Id), d.SensSolde, null, d.NomUtilisateur))
            .Where(d => d.Reste > 0)
            .ToList();
    }
}
