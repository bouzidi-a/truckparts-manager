using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain.Entities;

namespace TruckParts.Services;

internal static class Outils
{
    /// <summary>Texte facultatif saisi : null s'il est vide, sinon sans espaces autour.</summary>
    public static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();
}

/// <summary>Codes automatiques (CLI-00001, FRS-00001) tirés d'un compteur, en sautant ceux déjà pris à la main.</summary>
internal static class Codes
{
    public static async Task<string> ProchainAsync(
        TruckPartsDbContext db, string compteurCle, string prefixe, int chiffres, Func<string, Task<bool>> existe)
    {
        var compteur = db.Compteurs.Local.FirstOrDefault(c => c.TypeDocument == compteurCle && c.Annee == 0)
            ?? await db.Compteurs.SingleOrDefaultAsync(c => c.TypeDocument == compteurCle && c.Annee == 0);
        if (compteur is null)
        {
            compteur = new Compteur { TypeDocument = compteurCle, Annee = 0 };
            db.Compteurs.Add(compteur);
        }
        string code;
        do
        {
            compteur.Dernier++;
            code = prefixe + compteur.Dernier.ToString($"D{chiffres}");
        }
        while (await existe(code));
        return code;
    }
}
