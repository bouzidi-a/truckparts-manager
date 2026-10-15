using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain.Entities;

namespace TruckParts.Services.Ventes;

/// <summary>
/// Soldes des clients (docs/04 — Key rules) :
/// solde = solde initial + documents validés (ventes − avoirs et retours de consigne) − encaissements + remboursements.
/// Calculé en mémoire : SQLite ne sait pas multiplier des montants convertis en centimes.
/// </summary>
internal static class ComptesClients
{
    public static async Task<Dictionary<int, decimal>> SoldesAsync(TruckPartsDbContext db, IReadOnlyCollection<int> clientIds)
    {
        var initiaux = await db.Clients.AsNoTracking().Where(c => clientIds.Contains(c.Id))
            .Select(c => new { c.Id, c.SoldeInitial }).ToListAsync();
        var documents = await db.Documents.AsNoTracking()
            .Where(d => clientIds.Contains(d.ClientId) && d.Statut == StatutDocument.Valide && d.SensSolde != 0)
            .Select(d => new { d.ClientId, d.SensSolde, d.NetAPayer }).ToListAsync();
        var reglements = await db.Reglements.AsNoTracking().Where(r => clientIds.Contains(r.ClientId))
            .Select(r => new { r.ClientId, r.Sens, r.Montant }).ToListAsync();

        var soldes = initiaux.ToDictionary(c => c.Id, c => c.SoldeInitial);
        foreach (var d in documents) soldes[d.ClientId] += d.SensSolde * d.NetAPayer;
        foreach (var r in reglements) soldes[r.ClientId] -= r.Sens * r.Montant;
        return soldes;
    }

    public static async Task<decimal> SoldeAsync(TruckPartsDbContext db, int clientId) =>
        (await SoldesAsync(db, [clientId])).GetValueOrDefault(clientId);

    /// <summary>Montant déjà payé sur chaque document (encaissements − remboursements affectés).</summary>
    public static async Task<Dictionary<int, decimal>> PayesAsync(TruckPartsDbContext db, IReadOnlyCollection<int> documentIds)
    {
        var affectations = await db.AffectationsReglements.AsNoTracking()
            .Where(a => documentIds.Contains(a.DocumentId))
            .Join(db.Reglements, a => a.ReglementId, r => r.Id, (a, r) => new { a.DocumentId, a.Montant, r.Sens })
            .ToListAsync();
        return affectations.GroupBy(a => a.DocumentId).ToDictionary(g => g.Key, g => g.Sum(a => a.Sens * a.Montant));
    }
}
