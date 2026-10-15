using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;

namespace TruckParts.Data;

/// <summary>Crée ou met à jour la base (migrations) et ajoute les rôles livrés avec l'application.</summary>
public static class DatabaseInitializer
{
    private static readonly (string Code, string Nom)[] RolesSysteme =
    [
        (RoleCodes.Admin, "Administrateur"),
        (RoleCodes.Gerant, "Gérant"),
        (RoleCodes.Vendeur, "Vendeur comptoir"),
        (RoleCodes.Magasinier, "Magasinier"),
    ];

    /// <summary>Paramètre qui mémorise les droits déjà connus de la base, pour donner les nouveaux aux rôles livrés.</summary>
    public const string CleDroitsConnus = "systeme.droits_connus";

    /// <summary>Droits qui existaient à l'étape 1 (avant que la base mémorise les droits connus).</summary>
    private static readonly string[] DroitsEtape1 =
    [
        Permissions.UtilisateursGerer, Permissions.ParametresModifier, Permissions.ModelesModifier,
        Permissions.AuditConsulter, Permissions.SauvegardeGerer, Permissions.PrixAchatVoir,
        Permissions.VendreSousCout, Permissions.CreditDepasser, Permissions.DocumentsAnnuler, Permissions.StockAjuster,
    ];

    /// <summary>Zones créées avec le dépôt principal (docs/09 §2). REC, QUA et CON ne sont pas vendables.</summary>
    private static readonly (string Code, string Nom, TypeZone Type, bool Vendable)[] ZonesParDefaut =
    [
        ("RAY", "Rayonnage", TypeZone.Rayonnage, true),
        ("CPT", "Comptoir", TypeZone.Comptoir, true),
        ("SOL", "Sol / vrac (pièces lourdes)", TypeZone.Sol, true),
        ("EXT", "Extérieur", TypeZone.Exterieur, true),
        ("HUI", "Huiles et liquides", TypeZone.Huiles, true),
        ("RES", "Réserve", TypeZone.Reserve, true),
        ("REC", "Réception (pas encore rangé)", TypeZone.Reception, false),
        ("QUA", "Quarantaine (défectueux, garantie)", TypeZone.Quarantaine, false),
        ("CON", "Consignes (anciennes pièces à rendre)", TypeZone.Consignes, false),
    ];

    public static void Initialiser(TruckPartsDbContext db)
    {
        db.Database.Migrate();
        var baseNeuve = !db.Roles.Any();

        foreach (var (code, nom) in RolesSysteme)
        {
            var role = db.Roles.Include(r => r.Permissions).SingleOrDefault(r => r.Code == code);
            if (role is null)
            {
                role = new Role { Code = code, Nom = nom, Systeme = true };
                role.Permissions.AddRange(Permissions.ParDefaut(code).Select(p => new RolePermission { Permission = p }));
                db.Roles.Add(role);
            }
            else if (code == RoleCodes.Admin)
            {
                // L'administrateur reçoit aussi les droits ajoutés par une nouvelle version.
                var manquantes = Permissions.Toutes.Select(p => p.Code)
                    .Except(role.Permissions.Select(p => p.Permission));
                role.Permissions.AddRange(manquantes.Select(p => new RolePermission { Permission = p }));
            }
        }

        db.SaveChanges();

        DonnerNouveauxDroits(db, baseNeuve);
        // Le dépôt n'existe pas encore la première fois que l'étape 2 démarre : on crée alors les données de départ.
        if (CreerDepotParDefaut(db)) CreerReferentielsParDefaut(db);
        CreerClientComptoir(db);
    }

    public const string CodeClientComptoir = "COMPTOIR";

    /// <summary>Le client « Comptoir » des ventes anonymes au comptant (docs/03 M2).</summary>
    private static void CreerClientComptoir(TruckPartsDbContext db)
    {
        if (db.Clients.Any(c => c.EstComptoir)) return;
        var maintenant = DateTime.UtcNow;
        db.Clients.Add(new Client
        {
            Code = CodeClientComptoir,
            Nom = "Client comptoir",
            NomRecherche = "CLIENT COMPTOIR",
            Type = TypeClient.Particulier,
            NiveauPrix = NiveauPrix.Detail,
            EstComptoir = true,
            Notes = "Ventes au comptant sans nom de client.",
            CreeLeUtc = maintenant,
            ModifieLeUtc = maintenant,
        });
        db.SaveChanges();
    }

    /// <summary>Marques et modèles de camions courants en Algérie (modifiables ensuite).</summary>
    private static readonly (string Marque, string[] Modeles)[] VehiculesParDefaut =
    [
        ("Renault Trucks", ["Premium", "Magnum", "Kerax", "Midlum", "T", "C", "K", "D"]),
        ("Volvo", ["FH", "FM", "FMX", "FL", "FE"]),
        ("MAN", ["TGA", "TGS", "TGX", "TGM", "TGL", "F2000"]),
        ("Mercedes-Benz", ["Actros", "Axor", "Atego", "Arocs"]),
        ("DAF", ["XF", "CF", "LF"]),
        ("Scania", ["R", "G", "P", "S"]),
        ("Iveco", ["Stralis", "Trakker", "Eurocargo", "S-Way"]),
    ];

    private static readonly string[] FamillesParDefaut =
    [
        "Freinage", "Embrayage", "Filtration", "Moteur", "Refroidissement", "Transmission", "Suspension",
        "Direction", "Électricité", "Éclairage", "Air comprimé", "Échappement", "Carrosserie", "Cabine",
        "Huiles et lubrifiants", "Accessoires",
    ];

    /// <summary>Familles et véhicules de départ, si les listes sont vides.</summary>
    private static void CreerReferentielsParDefaut(TruckPartsDbContext db)
    {
        if (!db.MarquesVehicules.Any())
        {
            foreach (var (marque, modeles) in VehiculesParDefaut)
                db.MarquesVehicules.Add(new MarqueVehicule { Nom = marque, Modeles = modeles.Select(m => new ModeleVehicule { Nom = m }).ToList() });
        }
        if (!db.Familles.Any())
        {
            foreach (var famille in FamillesParDefaut) db.Familles.Add(new Famille { Nom = famille });
        }
        db.SaveChanges();
    }

    /// <summary>
    /// Un droit ajouté par une nouvelle version est donné aux rôles livrés qui l'auraient eu à leur création
    /// (ex. « articles.gerer » pour le Gérant et le Magasinier). Les choix faits ensuite par l'administrateur sont gardés.
    /// </summary>
    private static void DonnerNouveauxDroits(TruckPartsDbContext db, bool baseNeuve)
    {
        var parametre = db.Parametres.SingleOrDefault(p => p.Cle == CleDroitsConnus);
        var connus = parametre?.Valeur?.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet()
            ?? (baseNeuve ? Permissions.Toutes.Select(p => p.Code).ToHashSet() : DroitsEtape1.ToHashSet());
        var nouveaux = Permissions.Toutes.Select(p => p.Code).Where(c => !connus.Contains(c)).ToList();

        if (nouveaux.Count > 0)
        {
            foreach (var role in db.Roles.Include(r => r.Permissions).Where(r => r.Systeme && r.Code != RoleCodes.Admin).ToList())
            {
                var aDonner = Permissions.ParDefaut(role.Code).Intersect(nouveaux)
                    .Where(c => role.Permissions.All(p => p.Permission != c));
                role.Permissions.AddRange(aDonner.Select(c => new RolePermission { Permission = c }));
            }
        }

        var valeur = string.Join(',', Permissions.Toutes.Select(p => p.Code));
        if (parametre is null) db.Parametres.Add(new Parametre { Cle = CleDroitsConnus, Valeur = valeur });
        else parametre.Valeur = valeur;
        db.SaveChanges();
    }

    /// <summary>Premier démarrage de l'étape 2 : dépôt « MAG », ses zones et les emplacements REC, QUA, CON.</summary>
    private static bool CreerDepotParDefaut(TruckPartsDbContext db)
    {
        if (db.Depots.Any()) return false;

        var depot = new Depot { Code = "MAG", Nom = "Magasin principal" };
        db.Depots.Add(depot);
        foreach (var (code, nom, type, vendable) in ZonesParDefaut)
        {
            var zone = new Zone { Depot = depot, Code = code, Nom = nom, Type = type, Vendable = vendable };
            db.Zones.Add(zone);
            if (!vendable)
                db.Emplacements.Add(new Emplacement { Depot = depot, Zone = zone, Code = code, OrdreParcours = 900_000 });
        }
        db.SaveChanges();
        return true;
    }
}
