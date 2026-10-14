using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services;

/// <summary>Écrit et relit le journal d'audit (qui a fait quoi, quand, sur quel poste).</summary>
public sealed class AuditService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    TimeProvider horloge)
{
    public static string Poste => Environment.MachineName;

    public async Task EnregistrerAsync(
        string action, string entite, string? entiteId = null, string? details = null, string? nomUtilisateur = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        db.JournalAudit.Add(new JournalAudit
        {
            DateUtc = horloge.GetUtcNow().UtcDateTime,
            UtilisateurId = session.UtilisateurId,
            NomUtilisateur = nomUtilisateur ?? (session.EstConnecte ? session.NomUtilisateur : "système"),
            Action = action,
            Entite = entite,
            EntiteId = entiteId,
            Details = details,
            Poste = Poste,
        });
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<JournalAudit>> RechercherAsync(
        DateTime? duUtc = null, DateTime? auUtc = null, string? texte = null, int maximum = 500)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.JournalAudit.AsNoTracking().AsQueryable();
        if (duUtc is not null) requete = requete.Where(j => j.DateUtc >= duUtc);
        if (auUtc is not null) requete = requete.Where(j => j.DateUtc < auUtc);
        if (!string.IsNullOrWhiteSpace(texte))
        {
            var t = texte.Trim();
            requete = requete.Where(j =>
                j.Action.Contains(t) || j.NomUtilisateur.Contains(t) ||
                j.Entite.Contains(t) || (j.Details != null && j.Details.Contains(t)));
        }
        return await requete.OrderByDescending(j => j.DateUtc).ThenByDescending(j => j.Id).Take(maximum).ToListAsync();
    }
}
