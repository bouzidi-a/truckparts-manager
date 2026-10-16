using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Rapports;
using TruckParts.Services.Securite;

namespace TruckParts.Services;

/// <summary>Ce qui est fait d'une étape de la mise en service.</summary>
public sealed class EtatEtape
{
    public bool Fait { get; set; }
    public string? Par { get; set; }
    public DateTime? LeUtc { get; set; }
    public string? Note { get; set; }
}

public sealed record EtapeSuivie(EtapeMiseEnService Etape, EtatEtape Etat);

/// <summary>Liste de mise en service (docs/14) : chaque étape cochée garde qui l'a faite, quand, et une note.</summary>
public sealed class MiseEnServiceService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    TimeProvider horloge)
{
    public const string Cle = "mise_en_service";
    private static readonly JsonSerializerOptions Json = new();

    public async Task<IReadOnlyList<EtapeSuivie>> LireAsync()
    {
        var etats = await EtatsAsync();
        return MiseEnService.Etapes.Select(e => new EtapeSuivie(e, etats.GetValueOrDefault(e.Code) ?? new EtatEtape())).ToList();
    }

    public async Task<Resultat> CocherAsync(string code, bool fait, string? note)
    {
        if (!session.Peut(Permissions.ParametresModifier)) return Resultat.Echec("Seul le gérant (droit « paramètres ») coche la mise en service.");
        var etape = MiseEnService.Trouver(code);
        if (etape is null) return Resultat.Echec("Étape inconnue.");

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var parametre = await db.Parametres.SingleOrDefaultAsync(p => p.Cle == Cle);
        var etats = Lire(parametre?.Valeur);
        var etat = etats.GetValueOrDefault(code) ?? new EtatEtape();
        var change = etat.Fait != fait;
        etat.Note = Outils.Nettoyer(note);
        if (change)
        {
            etat.Fait = fait;
            etat.Par = fait ? session.NomUtilisateur : null;
            etat.LeUtc = fait ? horloge.GetUtcNow().UtcDateTime : null;
        }
        etats[code] = etat;
        var valeur = JsonSerializer.Serialize(etats, Json);
        if (parametre is null) db.Parametres.Add(new Parametre { Cle = Cle, Valeur = valeur });
        else parametre.Valeur = valeur;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        if (change)
            await audit.EnregistrerAsync(AuditActions.RecetteCochee, "MiseEnService", code, $"{etape.Titre} : {(fait ? "fait" : "à refaire")}");
        return Resultat.Succes;
    }

    /// <summary>La liste à imprimer (cases à cocher à la main pendant la mise en service).</summary>
    public async Task<TableauRapport> TableauAsync()
    {
        var etapes = await LireAsync();
        var lignes = etapes.Select(e => (IReadOnlyList<object?>)
        [
            e.Etape.Groupe, e.Etat.Fait ? "☑" : "☐", e.Etape.Titre, e.Etape.Detail,
            e.Etat.Fait ? $"{e.Etat.Par} {e.Etat.LeUtc:dd/MM/yyyy}" : "", e.Etat.Note ?? "",
        ]).ToList();
        var faites = etapes.Count(e => e.Etat.Fait);
        // Le type ne sert qu'au choix du modèle d'impression : celui des listes (comme le bon de préparation).
        return new TableauRapport(TypeRapport.FicheInventaire, "Mise en service du magasin", $"{faites} étape(s) faite(s) sur {etapes.Count}",
        [
            new ColonneRapport("Groupe", FormatValeur.Texte, 24),
            new ColonneRapport("Fait", FormatValeur.Texte, 9),
            new ColonneRapport("Étape", FormatValeur.Texte, 40),
            new ColonneRapport("Détail", FormatValeur.Texte, 70),
            new ColonneRapport("Par / le", FormatValeur.Texte, 26),
            new ColonneRapport("Note", FormatValeur.Texte, 40),
        ], lignes, null, "Cocher chaque étape quand elle est faite ; le détail de chaque étape est dans docs/14-mise-en-service.md.");
    }

    private async Task<Dictionary<string, EtatEtape>> EtatsAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return Lire(await db.Parametres.AsNoTracking().Where(p => p.Cle == Cle).Select(p => p.Valeur).SingleOrDefaultAsync());
    }

    private static Dictionary<string, EtatEtape> Lire(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, EtatEtape>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
