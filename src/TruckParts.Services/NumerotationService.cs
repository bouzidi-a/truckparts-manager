using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain.Entities;

namespace TruckParts.Services;

/// <summary>
/// Numéros de documents sans trou : PREFIXE-ANNEE-NNNNN (ex. FA-2026-00001), un compteur par type et par année.
/// Le numéro est pris au moment de la validation du document (voir docs/08 §5).
/// </summary>
public sealed class NumerotationService(IDbContextFactory<TruckPartsDbContext> fabrique)
{
    public async Task<string> ProchainNumeroAsync(string prefixe, int annee)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var compteur = await db.Compteurs.SingleOrDefaultAsync(c => c.TypeDocument == prefixe && c.Annee == annee);
        if (compteur is null)
        {
            compteur = new Compteur { TypeDocument = prefixe, Annee = annee, Dernier = 0 };
            db.Compteurs.Add(compteur);
        }
        compteur.Dernier++;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Formater(prefixe, annee, compteur.Dernier);
    }

    public static string Formater(string prefixe, int annee, int numero) => $"{prefixe}-{annee}-{numero:D5}";
}
