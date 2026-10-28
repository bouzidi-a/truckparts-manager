using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Stock;

public sealed record DepotResume(int Id, string Code, string Nom);

public sealed record ZoneResume(int Id, int DepotId, string Code, string Nom, TypeZone Type, bool Vendable)
{
    public string Libelle => $"{Code} — {Nom}";
}

public sealed record EmplacementResume(
    int Id, int DepotId, string DepotCode, int ZoneId, string ZoneCode, string ZoneNom, bool Vendable,
    string Code, int OrdreParcours, bool Actif, string? Notes, decimal? PoidsMax, int NombreArticles);

public sealed record ArticleDansEmplacement(int Id, string Code, string Designation, decimal Stock, bool Principal);

public sealed record ArticleSansEmplacement(int Id, string Code, string Designation, decimal Stock);

/// <summary>Résultat d'une création en série : codes créés et codes qui existaient déjà.</summary>
public sealed record BilanSerie(int Crees, int DejaExistants);

/// <summary>Dépôts, zones et emplacements en mode simple (docs/09). Modifier demande le droit « articles.gerer ».</summary>
public sealed class EmplacementService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit)
{
    private const string Refus = "Vous n'avez pas le droit de modifier les emplacements.";

    public async Task<IReadOnlyList<DepotResume>> ListerDepotsAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await db.Depots.AsNoTracking().Where(d => d.Actif).OrderBy(d => d.Id)
            .Select(d => new DepotResume(d.Id, d.Code, d.Nom)).ToListAsync();
    }

    public async Task<IReadOnlyList<ZoneResume>> ListerZonesAsync(int? depotId = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Zones.AsNoTracking();
        if (depotId is not null) requete = requete.Where(z => z.DepotId == depotId);
        return await requete.OrderBy(z => z.Id)
            .Select(z => new ZoneResume(z.Id, z.DepotId, z.Code, z.Nom, z.Type, z.Vendable)).ToListAsync();
    }

    public async Task<IReadOnlyList<EmplacementResume>> ListerAsync(
        int? depotId = null, int? zoneId = null, string? texte = null, bool inclureInactifs = true, int maximum = 5000)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Emplacements.AsNoTracking();
        if (depotId is not null) requete = requete.Where(e => e.DepotId == depotId);
        if (zoneId is not null) requete = requete.Where(e => e.ZoneId == zoneId);
        if (!inclureInactifs) requete = requete.Where(e => e.Actif);
        if (!string.IsNullOrWhiteSpace(texte))
        {
            var t = CodesEmplacement.Normaliser(texte);
            requete = requete.Where(e => e.Code.StartsWith(t));
        }
        return await requete
            .OrderBy(e => e.Code)
            .Take(maximum)
            .Select(e => new EmplacementResume(e.Id, e.DepotId, e.Depot.Code, e.ZoneId, e.Zone.Code, e.Zone.Nom, e.Zone.Vendable,
                e.Code, e.OrdreParcours, e.Actif, e.Notes, e.PoidsMax,
                db.ArticleEmplacements.Count(ae => ae.EmplacementId == e.Id)))
            .ToListAsync();
    }

    /// <summary>
    /// Crée une série d'emplacements (« allée C, travées 01–12, niveaux 1–5, casiers 01–10 » → 600 codes).
    /// Les codes qui existent déjà sont gardés tels quels.
    /// </summary>
    public async Task<Resultat<BilanSerie>> CreerSerieAsync(
        int depotId, int zoneId, string allee, Plage travees, Plage? niveaux, Plage? casiers)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<BilanSerie>.Echec(Refus);
        var generation = CodesEmplacement.Generer(allee, travees, niveaux, casiers);
        if (!generation.Ok) return Resultat<BilanSerie>.Echec(generation.Erreur!);

        await using var db = await fabrique.CreateDbContextAsync();
        var zone = await db.Zones.SingleOrDefaultAsync(z => z.Id == zoneId && z.DepotId == depotId);
        if (zone is null) return Resultat<BilanSerie>.Echec("Choisissez la zone.");

        var adresses = generation.Valeur!;
        var codes = adresses.Select(a => a.Code).ToList();
        var existants = (await db.Emplacements.Where(e => codes.Contains(e.Code))
            .Select(e => e.Code).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ordre = await ProchainOrdreAsync(db, depotId);

        var crees = 0;
        foreach (var a in adresses.Where(a => !existants.Contains(a.Code)))
        {
            ordre += 10;
            db.Emplacements.Add(new Emplacement
            {
                DepotId = depotId, ZoneId = zoneId, Code = a.Code,
                Allee = a.Allee, Travee = a.Travee, Niveau = a.Niveau, Casier = a.Casier,
                OrdreParcours = ordre,
            });
            crees++;
        }
        await db.SaveChangesAsync();

        if (crees > 0)
            await audit.EnregistrerAsync(AuditActions.EmplacementsCrees, "Emplacement", null,
                $"{crees} emplacement(s) de {adresses[0].Code} à {adresses[^1].Code} (zone {zone.Code})");
        return Resultat<BilanSerie>.Succes(new BilanSerie(crees, existants.Count));
    }

    /// <summary>Crée un seul emplacement au code libre (ex. SOL-04, EXT-02, HUI-01).</summary>
    public async Task<Resultat<int>> CreerAsync(int depotId, int zoneId, string code, string? notes = null)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        var c = CodesEmplacement.Simplifier(code);
        var tel = CodesEmplacement.Normaliser(code);
        if (c.Length == 0) return Resultat<int>.Echec("Indiquez le code de l'emplacement.");
        if (c.Length > 30) return Resultat<int>.Echec("Le code est trop long (30 caractères au plus).");

        await using var db = await fabrique.CreateDbContextAsync();
        var zone = await db.Zones.SingleOrDefaultAsync(z => z.Id == zoneId && z.DepotId == depotId);
        if (zone is null) return Resultat<int>.Echec("Choisissez la zone.");
        if (await db.Emplacements.AnyAsync(e => e.Code == c || e.Code == tel))
            return Resultat<int>.Echec($"L'emplacement « {c} » existe déjà (les codes sont uniques dans tous les dépôts).");

        var emplacement = Nouveau(depotId, zoneId, c, await ProchainOrdreAsync(db, depotId) + 10);
        emplacement.Notes = Outils.Nettoyer(notes);
        db.Emplacements.Add(emplacement);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.EmplacementsCrees, "Emplacement", emplacement.Id.ToString(), $"{c} (zone {zone.Code})");
        return Resultat<int>.Succes(emplacement.Id);
    }

    public async Task<Resultat> ModifierAsync(int id, int zoneId, int ordreParcours, bool actif, decimal? poidsMax, string? notes)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);
        if (poidsMax < 0) return Resultat.Echec("Le poids maximum ne peut pas être négatif.");

        await using var db = await fabrique.CreateDbContextAsync();
        var emplacement = await db.Emplacements.SingleOrDefaultAsync(e => e.Id == id);
        if (emplacement is null) return Resultat.Echec("Emplacement introuvable.");
        if (!await db.Zones.AnyAsync(z => z.Id == zoneId && z.DepotId == emplacement.DepotId))
            return Resultat.Echec("Choisissez la zone.");
        if (!actif && emplacement.Actif && await db.ArticleEmplacements.AnyAsync(ae => ae.EmplacementId == id && ae.Principal))
            return Resultat.Echec("Des articles ont cet emplacement comme emplacement principal : déplacez-les d'abord.");

        var changements = new List<string>();
        if (emplacement.ZoneId != zoneId) changements.Add("zone");
        if (emplacement.Actif != actif) changements.Add(actif ? "réactivé" : "désactivé");
        if (emplacement.OrdreParcours != ordreParcours) changements.Add("ordre de parcours");
        emplacement.ZoneId = zoneId;
        emplacement.OrdreParcours = ordreParcours;
        emplacement.Actif = actif;
        emplacement.PoidsMax = poidsMax;
        emplacement.Notes = Outils.Nettoyer(notes);
        await db.SaveChangesAsync();

        if (changements.Count > 0)
            await audit.EnregistrerAsync(AuditActions.EmplacementModifie, "Emplacement", id.ToString(),
                $"{emplacement.Code} : {string.Join(", ", changements)}");
        return Resultat.Succes;
    }

    /// <summary>
    /// Nouveau dépôt (deuxième magasin, entrepôt) avec une zone de rayonnage et une réception « CODE-REC » ; les autres
    /// zones et emplacements se créent ensuite comme pour le magasin principal.
    /// </summary>
    public async Task<Resultat<int>> CreerDepotAsync(string code, string nom, string? adresse)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        var c = CodesEmplacement.Normaliser(code);
        if (c.Length is 0 or > 6) return Resultat<int>.Echec("Le code du dépôt fait de 1 à 6 caractères (ex. DEP2, ENT).");
        if (string.IsNullOrWhiteSpace(nom)) return Resultat<int>.Echec("Indiquez le nom du dépôt.");

        await using var db = await fabrique.CreateDbContextAsync();
        if (await db.Depots.AnyAsync(d => d.Code == c)) return Resultat<int>.Echec($"Le dépôt « {c} » existe déjà.");
        var reception = $"{c}-REC";
        if (await db.Emplacements.AnyAsync(e => e.Code == reception)) return Resultat<int>.Echec($"L'emplacement « {reception} » existe déjà.");
        var depot = new Depot { Code = c, Nom = nom.Trim(), Adresse = Outils.Nettoyer(adresse) };
        db.Depots.Add(depot);
        db.Zones.Add(new Zone { Depot = depot, Code = "RAY", Nom = "Rayonnage", Type = TypeZone.Rayonnage, Vendable = true });
        var zoneRec = new Zone { Depot = depot, Code = "REC", Nom = "Réception (pas encore rangé)", Type = TypeZone.Reception, Vendable = false };
        db.Zones.Add(zoneRec);
        db.Emplacements.Add(new Emplacement { Depot = depot, Zone = zoneRec, Code = reception, OrdreParcours = 900_000 });
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.DepotCree, "Depot", depot.Id.ToString(), $"{c} — {depot.Nom}");
        return Resultat<int>.Succes(depot.Id);
    }

    public async Task<Resultat<int>> CreerZoneAsync(int depotId, string code, string nom, TypeZone type, bool vendable)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        var c = CodesEmplacement.Normaliser(code);
        if (c.Length is 0 or > 10) return Resultat<int>.Echec("Le code de zone fait de 1 à 10 caractères (ex. HUI, RES2).");
        if (string.IsNullOrWhiteSpace(nom)) return Resultat<int>.Echec("Indiquez le nom de la zone.");

        await using var db = await fabrique.CreateDbContextAsync();
        if (!await db.Depots.AnyAsync(d => d.Id == depotId)) return Resultat<int>.Echec("Dépôt introuvable.");
        if (await db.Zones.AnyAsync(z => z.DepotId == depotId && z.Code == c))
            return Resultat<int>.Echec($"La zone « {c} » existe déjà.");
        var zone = new Zone { DepotId = depotId, Code = c, Nom = nom.Trim(), Type = type, Vendable = vendable };
        db.Zones.Add(zone);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.EmplacementModifie, "Zone", zone.Id.ToString(), $"Création : {c} — {zone.Nom}");
        return Resultat<int>.Succes(zone.Id);
    }

    public async Task<IReadOnlyList<ArticleDansEmplacement>> ContenuAsync(int emplacementId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await db.Articles.AsNoTracking()
            .Where(a => a.Emplacements.Any(e => e.EmplacementId == emplacementId))
            .OrderBy(a => a.Code)
            .Select(a => new ArticleDansEmplacement(a.Id, a.Code, a.Designation, a.StockQte,
                a.Emplacements.Any(e => e.EmplacementId == emplacementId && e.Principal)))
            .ToListAsync();
    }

    /// <summary>Contrôle de docs/09 §5 : articles actifs sans emplacement principal (stock en premier).</summary>
    public async Task<IReadOnlyList<ArticleSansEmplacement>> ArticlesSansEmplacementAsync(int maximum = 2000)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var liste = await db.Articles.AsNoTracking()
            .Where(a => a.Actif && !a.Emplacements.Any(e => e.Principal))
            .Select(a => new ArticleSansEmplacement(a.Id, a.Code, a.Designation, a.StockQte))
            .ToListAsync();
        return liste.OrderByDescending(a => a.Stock > 0).ThenBy(a => a.Code).Take(maximum).ToList();
    }

    /// <summary>
    /// Emplacement actif portant ce code (dans le premier dépôt qui l'a). Avec <paramref name="creerSiAbsent"/>,
    /// il est créé dans le dépôt principal, dans la zone de son préfixe (SOL-04 → SOL) ou en rayonnage.
    /// </summary>
    internal static async Task<Emplacement?> TrouverAsync(TruckPartsDbContext db, string code, bool creerSiAbsent = false)
    {
        // Le code exact d'abord (un ancien A-03 reste trouvé), puis sa forme simple (« a19 » → A019).
        var tel = CodesEmplacement.Normaliser(code);
        if (tel.Length == 0) return null;
        var c = CodesEmplacement.Simplifier(code);
        Emplacement? Local(string x) => db.Emplacements.Local.FirstOrDefault(e => string.Equals(e.Code, x, StringComparison.OrdinalIgnoreCase));
        var trouve = Local(tel) ?? await db.Emplacements.Where(e => e.Code == tel).OrderBy(e => e.DepotId).FirstOrDefaultAsync()
            ?? (c == tel ? null : Local(c) ?? await db.Emplacements.Where(e => e.Code == c).OrderBy(e => e.DepotId).FirstOrDefaultAsync());
        if (trouve is not null || !creerSiAbsent || c.Length > 30) return trouve;

        var depot = await db.Depots.OrderBy(d => d.Id).FirstAsync();
        var prefixe = c.Split('-')[0];
        var zones = await db.Zones.Where(z => z.DepotId == depot.Id).ToListAsync();
        var zone = zones.FirstOrDefault(z => string.Equals(z.Code, prefixe, StringComparison.OrdinalIgnoreCase))
            ?? zones.FirstOrDefault(z => z.Type == TypeZone.Rayonnage)
            ?? zones.First();
        var parties = c.Split('-');
        var nouveau = Nouveau(depot.Id, zone.Id, c, await ProchainOrdreAsync(db, depot.Id) + 10);
        if (zone.Type == TypeZone.Rayonnage && parties.Length == 1 && c.Length == 4 && char.IsAsciiLetter(c[0]))
        {
            nouveau.Allee = c[..1];
            nouveau.Travee = c[1..];
        }
        else if (zone.Type == TypeZone.Rayonnage && parties.Length >= 2)
        {
            nouveau.Allee = parties[0];
            nouveau.Travee = parties[1];
            nouveau.Niveau = parties.Length > 2 ? parties[2] : null;
            nouveau.Casier = parties.Length > 3 ? parties[3] : null;
        }
        db.Emplacements.Add(nouveau);
        return nouveau;
    }

    private static Emplacement Nouveau(int depotId, int zoneId, string code, int ordre) =>
        new() { DepotId = depotId, ZoneId = zoneId, Code = code, OrdreParcours = ordre };

    private static async Task<int> ProchainOrdreAsync(TruckPartsDbContext db, int depotId)
    {
        // Les zones non vendables (REC, QUA, CON) sont à la fin du parcours (900 000) et ne comptent pas.
        var enBase = await db.Emplacements.Where(e => e.DepotId == depotId && e.OrdreParcours < 900_000)
            .MaxAsync(e => (int?)e.OrdreParcours) ?? 0;
        var enMemoire = db.Emplacements.Local.Where(e => e.DepotId == depotId && e.OrdreParcours < 900_000)
            .Select(e => e.OrdreParcours).DefaultIfEmpty(0).Max();
        return Math.Max(enBase, enMemoire);
    }

}
