using System.Globalization;
using TruckParts.Domain.Entities;

namespace TruckParts.Services.Tiers;

/// <summary>Journal d'audit des fiches client et fournisseur : conditions, solde initial et autres champs séparés.</summary>
internal static class TiersAudit
{
    private static readonly string[] ChampsConditions = ["Niveau de prix", "Remise", "Plafond", "Délai", "Bloqué"];
    public const string ChampSolde = "Solde initial";

    public static async Task EnregistrerChangementsAsync(
        AuditService audit, string entite, int id, string code, Dictionary<string, string> avant, Dictionary<string, string> apres)
    {
        var changes = avant.Keys.Where(k => avant[k] != apres[k]).ToList();
        var conditions = changes.Where(ChampsConditions.Contains).Select(k => $"{k} {avant[k]} → {apres[k]}").ToList();
        var autres = changes.Where(k => !ChampsConditions.Contains(k) && k != ChampSolde).ToList();
        if (conditions.Count > 0)
            await audit.EnregistrerAsync(AuditActions.ConditionsClientModifiees, entite, id.ToString(), $"{code} : {string.Join(", ", conditions)}");
        if (changes.Contains(ChampSolde))
            await audit.EnregistrerAsync(AuditActions.SoldeInitialModifie, entite, id.ToString(), $"{code} : {avant[ChampSolde]} → {apres[ChampSolde]}");
        if (autres.Count > 0)
            await audit.EnregistrerAsync(entite == "Client" ? AuditActions.ClientModifie : AuditActions.FournisseurModifie,
                entite, id.ToString(), $"{code} : {string.Join(", ", autres)}");
    }

    public static string Montant(decimal montant) => $"{montant.ToString("#,0.00", CultureInfo.GetCultureInfo("fr-FR"))} DA";
}
