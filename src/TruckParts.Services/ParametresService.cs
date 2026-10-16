using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Securite;

namespace TruckParts.Services;

/// <summary>Lit et enregistre les sections de paramètres (société, fiscalité, sauvegarde…).</summary>
public sealed class ParametresService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    AppPaths chemins,
    ImagesService? images = null)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public async Task<T> LireAsync<T>(string cle) where T : class, new()
    {
        var section = await LireSectionAsync<T>(cle);
        // Les imprimantes sont celles de ce poste quand il en a choisi (plusieurs PC, chacun ses imprimantes).
        if (section is ModelesImpression modeles && await LireSectionAsync<ImprimantesPoste>(ClesParametres.Imprimantes(AuditService.Poste), absentSiVide: true) is { } poste)
        {
            modeles.ImprimanteA4 = poste.ImprimanteA4;
            modeles.ImprimanteTicket = poste.ImprimanteTicket;
        }
        return section;
    }

    private async Task<T> LireSectionAsync<T>(string cle) where T : class, new() => await LireSectionAsync<T>(cle, absentSiVide: false) ?? new T();

    private async Task<T?> LireSectionAsync<T>(string cle, bool absentSiVide) where T : class, new()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var valeur = await db.Parametres.AsNoTracking().Where(p => p.Cle == cle).Select(p => p.Valeur).SingleOrDefaultAsync();
        if (string.IsNullOrWhiteSpace(valeur)) return absentSiVide ? null : new T();
        return JsonSerializer.Deserialize<T>(valeur, Json) ?? new T();
    }

    /// <summary>
    /// Enregistre une section ; exige le droit « parametres.modifier » (« sauvegarde.gerer » pour la sauvegarde,
    /// « tiers.conditions » pour les tarifs par type de client).
    /// </summary>
    public async Task<Resultat> EnregistrerAsync<T>(string cle, T valeur) where T : class, new()
    {
        var droit = cle switch
        {
            ClesParametres.Sauvegarde => Permissions.SauvegardeGerer,
            ClesParametres.TarifsClients => Permissions.TiersConditions,
            ClesParametres.Stock => Permissions.ParametresModifier,
            ClesParametres.ModelesImpression or ClesParametres.CalibrationImpression or ClesParametres.ApresVente => Permissions.ModelesModifier,
            _ => Permissions.ParametresModifier,
        };
        if (!session.Peut(droit)) return Resultat.Echec("Vous n'avez pas le droit de modifier ces paramètres.");

        var avant = await LireAsync<T>(cle);
        var champs = ChampsModifies(avant, valeur);
        if (valeur is ModelesImpression modeles)
        {
            // Imprimantes : gardées pour ce poste ; la section commune garde celles qu'elle avait (celles des autres PC).
            await EcrireAsync(ClesParametres.Imprimantes(AuditService.Poste),
                JsonSerializer.Serialize(new ImprimantesPoste { ImprimanteA4 = modeles.ImprimanteA4, ImprimanteTicket = modeles.ImprimanteTicket }, Json));
            var commune = await LireSectionAsync<ModelesImpression>(cle);
            var copie = JsonSerializer.Deserialize<ModelesImpression>(JsonSerializer.Serialize(modeles, Json), Json)!;
            copie.ImprimanteA4 = commune.ImprimanteA4 ?? modeles.ImprimanteA4;
            copie.ImprimanteTicket = commune.ImprimanteTicket ?? modeles.ImprimanteTicket;
            await EcrireAsync(cle, JsonSerializer.Serialize(copie, Json));
        }
        else
            await EcrireAsync(cle, JsonSerializer.Serialize(valeur, Json));

        if (champs.Count > 0)
            await audit.EnregistrerAsync(AuditActions.ParametresModifies, "Parametres", cle, string.Join(", ", champs));
        return Resultat.Succes;
    }

    /// <summary>Préférences d'affichage du poste : pas de droit particulier, pas d'audit.</summary>
    public async Task<string?> LirePreferenceAsync(string cle)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await db.Parametres.AsNoTracking().Where(p => p.Cle == cle).Select(p => p.Valeur).SingleOrDefaultAsync();
    }

    public Task EnregistrerPreferenceAsync(string cle, string valeur) => EcrireAsync(cle, valeur);

    /// <summary>Copie le logo choisi dans le dossier Images de l'application et retourne son nom de fichier.</summary>
    public string ImporterLogo(string cheminSource)
    {
        var extension = Path.GetExtension(cheminSource).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".bmp"))
            throw new InvalidOperationException("Format d'image non pris en charge (PNG, JPG ou BMP).");
        var nom = $"logo_{DateTime.Now:yyyyMMddHHmmss}{extension}";
        File.Copy(cheminSource, Path.Combine(chemins.DossierImages, nom), overwrite: true);
        images?.Publier(nom);
        return nom;
    }

    public string? CheminImage(string? nomFichier) =>
        string.IsNullOrWhiteSpace(nomFichier) ? null : images?.Assurer(nomFichier) ?? Path.Combine(chemins.DossierImages, nomFichier);

    private async Task EcrireAsync(string cle, string valeur)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var parametre = await db.Parametres.SingleOrDefaultAsync(p => p.Cle == cle);
        if (parametre is null) db.Parametres.Add(new Parametre { Cle = cle, Valeur = valeur });
        else parametre.Valeur = valeur;
        await db.SaveChangesAsync();
    }

    private static List<string> ChampsModifies<T>(T avant, T apres) =>
        typeof(T).GetProperties()
            .Where(p => !Equals(p.GetValue(avant), p.GetValue(apres)))
            .Select(p => p.Name)
            .ToList();
}
