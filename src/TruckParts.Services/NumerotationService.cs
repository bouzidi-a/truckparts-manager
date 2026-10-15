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

    /// <summary>
    /// Prend le numéro suivant dans le contexte (et donc la transaction) de l'appelant : si la validation du document
    /// échoue, la transaction est annulée et le numéro n'est pas consommé — pas de trou.
    /// </summary>
    internal static async Task<string> PrendreAsync(TruckPartsDbContext db, string prefixe, int annee)
    {
        var compteur = db.Compteurs.Local.FirstOrDefault(c => c.TypeDocument == prefixe && c.Annee == annee)
            ?? await db.Compteurs.SingleOrDefaultAsync(c => c.TypeDocument == prefixe && c.Annee == annee);
        if (compteur is null)
        {
            compteur = new Compteur { TypeDocument = prefixe, Annee = annee, Dernier = 0 };
            db.Compteurs.Add(compteur);
        }
        compteur.Dernier++;
        return Formater(prefixe, annee, compteur.Dernier);
    }
}
