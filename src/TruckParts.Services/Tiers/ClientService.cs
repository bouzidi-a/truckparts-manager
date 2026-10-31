using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Tiers;

public sealed record ClientResume(
    int Id, string Code, string Nom, TypeClient Type, string? Telephone, string? Ville, NiveauPrix NiveauPrix,
    decimal RemisePct, decimal PlafondCredit, bool Bloque, bool Actif, bool EstComptoir, decimal Solde)
{
    public string TypeLibelle => Libelles.Client(Type);
    public string NiveauLibelle => Libelles.Niveau(NiveauPrix);
}

public sealed record FiltreClients(
    string? Texte = null, TypeClient? Type = null, bool BloquesSeulement = false, bool AvecSoldeSeulement = false,
    bool InclureInactifs = false, int Maximum = 300);

public sealed record VehiculeSaisie(
    int? ModeleVehiculeId, string? Immatriculation, string? Vin, string? NumeroParc, int? Annee, string? Moteur, string? Notes,
    string? ModeleNom = null);

/// <summary>Un camion du client, pour le choisir dans une vente.</summary>
public sealed record VehiculeChoix(int Id, int? ModeleVehiculeId, string Libelle);

public sealed record FavoriSaisie(int ArticleId, string? Code = null, string? Designation = null, decimal Stock = 0, decimal Prix = 0);

/// <summary>Tout le contenu d'une fiche client.</summary>
public sealed class ClientFiche
{
    public int? Id { get; set; }
    public string Code { get; set; } = "";
    public TypeClient Type { get; set; } = TypeClient.Particulier;
    public string Nom { get; set; } = "";
    public string? FormeJuridique { get; set; }
    public string? Activite { get; set; }
    public string? Contact { get; set; }
    public string? Telephone { get; set; }
    public string? Telephone2 { get; set; }
    public string? Email { get; set; }
    public string? Adresse { get; set; }
    public string? Ville { get; set; }
    public string? Rc { get; set; }
    public string? Nif { get; set; }
    public string? Nis { get; set; }
    public string? Ai { get; set; }
    public string? Notes { get; set; }
    public bool Actif { get; set; } = true;

    public NiveauPrix NiveauPrix { get; set; } = NiveauPrix.Detail;
    public decimal RemisePct { get; set; }
    public decimal PlafondCredit { get; set; }
    public int DelaiPaiementJours { get; set; }
    public bool Bloque { get; set; }
    public decimal SoldeInitial { get; set; }

    /// <summary>Lecture seule : solde actuel (solde initial + ventes − avoirs − règlements).</summary>
    public decimal Solde { get; set; }
    public bool EstComptoir { get; set; }

    public List<VehiculeSaisie> Vehicules { get; set; } = [];
    public List<FavoriSaisie> Favoris { get; set; } = [];

    public DateTime? CreeLeUtc { get; set; }
    public DateTime? ModifieLeUtc { get; set; }
}

/// <summary>
/// Clients (docs/03 M2). Créer et modifier : droit « tiers.gerer ». Conditions de vente (niveau de prix, remise,
/// plafond, délai, blocage) et solde initial : droit « tiers.conditions », écrits au journal d'audit.
/// </summary>
public sealed class ClientService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    ParametresService parametres,
    TimeProvider horloge)
{
    private const string Refus = "Vous n'avez pas le droit de créer ou modifier les clients.";
    private const string RefusConditions = "Vous n'avez pas le droit de modifier les conditions de vente (niveau de prix, remise, plafond, délai, blocage) ni le solde initial.";
    public const string PrefixeCode = ""; // codes automatiques : 1, 2, 3…

    public async Task<IReadOnlyList<ClientResume>> RechercherAsync(FiltreClients filtre)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.Clients.AsNoTracking();
        if (!filtre.InclureInactifs) requete = requete.Where(c => c.Actif);
        if (filtre.Type is { } type) requete = requete.Where(c => c.Type == type);
        if (filtre.BloquesSeulement) requete = requete.Where(c => c.Bloque);

        if (!string.IsNullOrWhiteSpace(filtre.Texte))
        {
            var mots = Normalisation.Texte(filtre.Texte).Split(' ');
            var parNom = db.Clients.AsQueryable();
            foreach (var mot in mots) parNom = parNom.Where(c => c.NomRecherche.Contains(mot));
            var idsNom = parNom.Select(c => c.Id);

            var cle = Normalisation.Reference(filtre.Texte);
            var code = NormaliserCode(filtre.Texte);
            var chiffres = Normalisation.Chiffres(filtre.Texte);
            var idsAutres = db.Clients.Where(c =>
                    (code.Length > 0 && c.Code.Contains(code)) ||
                    (chiffres.Length >= 3 && c.TelephonesRecherche.Contains(chiffres)) ||
                    (cle.Length >= 3 && c.Nif != null && c.Nif.Contains(cle)) ||
                    (cle.Length >= 3 && c.Vehicules.Any(v => v.ImmatriculationRecherche.Contains(cle))))
                .Select(c => c.Id);
            requete = requete.Where(c => idsNom.Contains(c.Id) || idsAutres.Contains(c.Id));
        }

        // Sans filtre sur le solde, on ne lit que le maximum demandé ; avec, on calcule le solde de tous les candidats.
        var candidats = await requete
            .OrderByDescending(c => c.EstComptoir).ThenBy(c => c.NomRecherche)
            .Take(filtre.AvecSoldeSeulement ? int.MaxValue : filtre.Maximum)
            .Select(c => new ClientResume(c.Id, c.Code, c.Nom, c.Type, c.Telephone, c.Ville, c.NiveauPrix, c.RemisePct,
                c.PlafondCredit, c.Bloque, c.Actif, c.EstComptoir, c.SoldeInitial))
            .ToListAsync();
        var soldes = await Ventes.ComptesClients.SoldesAsync(db, candidats.Select(c => c.Id).ToList());
        return candidats.Select(c => c with { Solde = soldes.GetValueOrDefault(c.Id) })
            .Where(c => !filtre.AvecSoldeSeulement || c.Solde != 0)
            .Take(filtre.Maximum)
            .ToList();
    }

    /// <summary>Résumé d'un client (avec son solde), pour l'en-tête d'une vente.</summary>
    public async Task<ClientResume?> ResumeAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var c = await db.Clients.AsNoTracking().Where(x => x.Id == id)
            .Select(c => new ClientResume(c.Id, c.Code, c.Nom, c.Type, c.Telephone, c.Ville, c.NiveauPrix, c.RemisePct,
                c.PlafondCredit, c.Bloque, c.Actif, c.EstComptoir, c.SoldeInitial))
            .SingleOrDefaultAsync();
        return c is null ? null : c with { Solde = await Ventes.ComptesClients.SoldeAsync(db, id) };
    }

    public async Task<IReadOnlyList<VehiculeChoix>> VehiculesAsync(int clientId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var liste = await db.VehiculesClients.AsNoTracking().Where(v => v.ClientId == clientId).OrderBy(v => v.Id)
            .Select(v => new { v.Id, v.ModeleVehiculeId, Modele = v.ModeleVehicule != null ? v.ModeleVehicule.MarqueVehicule.Nom + " " + v.ModeleVehicule.Nom : null,
                v.Immatriculation, v.NumeroParc })
            .ToListAsync();
        return liste.Select(v => new VehiculeChoix(v.Id, v.ModeleVehiculeId,
            string.Join(" · ", new[] { v.Modele, v.Immatriculation, v.NumeroParc is null ? null : $"parc {v.NumeroParc}" }.Where(x => !string.IsNullOrWhiteSpace(x))))).ToList();
    }

    /// <summary>Le client « Comptoir » des ventes anonymes.</summary>
    public async Task<ClientResume> ComptoirAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var id = await db.Clients.Where(c => c.EstComptoir).Select(c => c.Id).FirstAsync();
        return (await ResumeAsync(id))!;
    }

    public async Task<ClientFiche?> LireAsync(int id)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var c = await db.Clients.AsNoTracking()
            .Include(x => x.Vehicules).ThenInclude(v => v.ModeleVehicule!).ThenInclude(m => m.MarqueVehicule)
            .Include(x => x.Favoris).ThenInclude(f => f.Article)
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (c is null) return null;

        return new ClientFiche
        {
            Id = c.Id, Code = c.Code, Type = c.Type, Nom = c.Nom, FormeJuridique = c.FormeJuridique, Activite = c.Activite,
            Contact = c.Contact, Telephone = c.Telephone, Telephone2 = c.Telephone2, Email = c.Email, Adresse = c.Adresse,
            Ville = c.Ville, Rc = c.Rc, Nif = c.Nif, Nis = c.Nis, Ai = c.Ai, Notes = c.Notes, Actif = c.Actif,
            NiveauPrix = c.NiveauPrix, RemisePct = c.RemisePct, PlafondCredit = c.PlafondCredit,
            DelaiPaiementJours = c.DelaiPaiementJours, Bloque = c.Bloque, SoldeInitial = c.SoldeInitial, Solde = await Ventes.ComptesClients.SoldeAsync(db, c.Id),
            EstComptoir = c.EstComptoir,
            Vehicules = c.Vehicules.OrderBy(v => v.Id).Select(v => new VehiculeSaisie(v.ModeleVehiculeId, v.Immatriculation, v.Vin,
                v.NumeroParc, v.Annee, v.Moteur, v.Notes,
                v.ModeleVehicule is null ? null : $"{v.ModeleVehicule.MarqueVehicule.Nom} {v.ModeleVehicule.Nom}")).ToList(),
            Favoris = c.Favoris.OrderBy(f => f.Article.Code).Select(f => new FavoriSaisie(f.ArticleId, f.Article.Code, f.Article.Designation,
                f.Article.StockQte, PrixClient(f.Article, c.NiveauPrix, c.RemisePct))).ToList(),
            CreeLeUtc = c.CreeLeUtc, ModifieLeUtc = c.ModifieLeUtc,
        };
    }

    /// <summary>Conditions proposées pour un nouveau client de ce type (Tarifs par type de client).</summary>
    public async Task<TarifTypeClient> ConditionsParDefautAsync(TypeClient type) =>
        (await parametres.LireAsync<TarifsClients>(ClesParametres.TarifsClients)).Pour(type);

    public Task<TarifsClients> LireTarifsAsync() => parametres.LireAsync<TarifsClients>(ClesParametres.TarifsClients);

    public Task<Resultat> EnregistrerTarifsAsync(TarifsClients tarifs)
    {
        if (tarifs.Types.Any(t => t.RemisePct is < 0 or > 100))
            return Task.FromResult(Resultat.Echec("La remise est un pourcentage entre 0 et 100."));
        return parametres.EnregistrerAsync(ClesParametres.TarifsClients, tarifs);
    }

    /// <summary>Crée (Id vide) ou modifie un client. Renvoie son identifiant.</summary>
    public async Task<Resultat<int>> EnregistrerAsync(ClientFiche fiche)
    {
        if (!session.Peut(Permissions.TiersGerer)) return Resultat<int>.Echec(Refus);
        if (Valider(fiche) is { } erreur) return Resultat<int>.Echec(erreur);
        var peutConditions = session.Peut(Permissions.TiersConditions);
        var estNouveau = fiche.Id is null;

        await using var db = await fabrique.CreateDbContextAsync();
        Client client;
        if (estNouveau)
        {
            client = new Client { CreeLeUtc = horloge.GetUtcNow().UtcDateTime };
            if (!peutConditions)
            {
                // Sans le droit : les conditions du type de client s'appliquent, sans crédit ni solde.
                if (fiche.SoldeInitial != 0 || fiche.PlafondCredit != 0 || fiche.Bloque || fiche.DelaiPaiementJours != 0)
                    return Resultat<int>.Echec(RefusConditions);
                var tarif = await ConditionsParDefautAsync(fiche.Type);
                fiche.NiveauPrix = tarif.NiveauPrix;
                fiche.RemisePct = tarif.RemisePct;
            }
            db.Clients.Add(client);
        }
        else
        {
            var existant = await db.Clients.Include(c => c.Vehicules).Include(c => c.Favoris).AsSplitQuery()
                .SingleOrDefaultAsync(c => c.Id == fiche.Id);
            if (existant is null) return Resultat<int>.Echec("Client introuvable.");
            client = existant;
            if (!peutConditions && ConditionsDifferentes(client, fiche)) return Resultat<int>.Echec(RefusConditions);
            if (client.EstComptoir && !fiche.Actif) return Resultat<int>.Echec("Le client comptoir ne peut pas être désactivé.");
            if (client.EstComptoir && fiche.Bloque) return Resultat<int>.Echec("Le client comptoir ne peut pas être bloqué.");
        }

        var code = NormaliserCode(fiche.Code);
        if (client.EstComptoir) code = client.Code;
        if (code.Length == 0) code = await Codes.ProchainAsync(db, "CLI", PrefixeCode, 1, c => db.Clients.AnyAsync(x => x.Code == c));
        if (await db.Clients.AnyAsync(c => c.Code == code && c.Id != client.Id))
            return Resultat<int>.Echec($"Le code client « {code} » est déjà utilisé.");

        var modeles = fiche.Vehicules.Where(v => v.ModeleVehiculeId is not null).Select(v => v.ModeleVehiculeId!.Value).Distinct().ToList();
        if (await db.ModelesVehicules.CountAsync(m => modeles.Contains(m.Id)) != modeles.Count)
            return Resultat<int>.Echec("Un des modèles de camion n'existe plus.");
        var articles = fiche.Favoris.Select(f => f.ArticleId).Distinct().ToList();
        if (await db.Articles.CountAsync(a => articles.Contains(a.Id)) != articles.Count)
            return Resultat<int>.Echec("Un des articles favoris n'existe plus.");

        var avant = estNouveau ? null : Instantane(client);

        client.Code = code;
        client.Type = fiche.Type;
        client.Nom = fiche.Nom.Trim();
        client.NomRecherche = Normalisation.Texte(fiche.Nom);
        client.FormeJuridique = Outils.Nettoyer(fiche.FormeJuridique);
        client.Activite = Outils.Nettoyer(fiche.Activite);
        client.Contact = Outils.Nettoyer(fiche.Contact);
        client.Telephone = Outils.Nettoyer(fiche.Telephone);
        client.Telephone2 = Outils.Nettoyer(fiche.Telephone2);
        client.TelephonesRecherche = $"{Normalisation.Chiffres(fiche.Telephone)} {Normalisation.Chiffres(fiche.Telephone2)}".Trim();
        client.Email = Outils.Nettoyer(fiche.Email);
        client.Adresse = Outils.Nettoyer(fiche.Adresse);
        client.Ville = Outils.Nettoyer(fiche.Ville);
        client.Rc = Outils.Nettoyer(fiche.Rc)?.ToUpperInvariant();
        client.Nif = Outils.Nettoyer(fiche.Nif)?.ToUpperInvariant();
        client.Nis = Outils.Nettoyer(fiche.Nis)?.ToUpperInvariant();
        client.Ai = Outils.Nettoyer(fiche.Ai)?.ToUpperInvariant();
        client.Notes = Outils.Nettoyer(fiche.Notes);
        client.Actif = fiche.Actif || client.EstComptoir;
        client.NiveauPrix = fiche.NiveauPrix;
        client.RemisePct = fiche.RemisePct;
        client.PlafondCredit = fiche.PlafondCredit;
        client.DelaiPaiementJours = fiche.DelaiPaiementJours;
        client.Bloque = fiche.Bloque;
        client.SoldeInitial = fiche.SoldeInitial;
        client.ModifieLeUtc = horloge.GetUtcNow().UtcDateTime;

        client.Vehicules.Clear();
        client.Vehicules.AddRange(fiche.Vehicules.Select(v => new VehiculeClient
        {
            ModeleVehiculeId = v.ModeleVehiculeId,
            Immatriculation = Outils.Nettoyer(v.Immatriculation)?.ToUpperInvariant(),
            ImmatriculationRecherche = Normalisation.Reference(v.Immatriculation),
            Vin = Outils.Nettoyer(v.Vin)?.ToUpperInvariant(),
            NumeroParc = Outils.Nettoyer(v.NumeroParc),
            Annee = v.Annee,
            Moteur = Outils.Nettoyer(v.Moteur),
            Notes = Outils.Nettoyer(v.Notes),
        }));
        client.Favoris.RemoveAll(f => !articles.Contains(f.ArticleId));
        foreach (var id in articles.Where(id => client.Favoris.All(f => f.ArticleId != id)))
            client.Favoris.Add(new ClientFavori { ArticleId = id });

        await db.SaveChangesAsync();

        if (estNouveau)
        {
            await audit.EnregistrerAsync(AuditActions.ClientCree, "Client", client.Id.ToString(), $"{client.Code} — {client.Nom}");
            if (client.SoldeInitial != 0)
                await audit.EnregistrerAsync(AuditActions.SoldeInitialModifie, "Client", client.Id.ToString(),
                    $"{client.Code} : {Montant(client.SoldeInitial)}");
        }
        else
        {
            await TiersAudit.EnregistrerChangementsAsync(audit, "Client", client.Id, client.Code, avant!, Instantane(client));
        }
        return Resultat<int>.Succes(client.Id);
    }

    /// <summary>Prix de vente d'un article pour un client : son niveau de prix, moins sa remise, au centime près.</summary>
    public async Task<decimal?> PrixPourClientAsync(int articleId, int clientId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId);
        var article = await db.Articles.AsNoTracking().SingleOrDefaultAsync(a => a.Id == articleId);
        if (client is null || article is null) return null;
        return PrixClient(article, client.NiveauPrix, client.RemisePct);
    }

    public static decimal PrixPourNiveau(Article article, NiveauPrix niveau)
    {
        var prix = niveau switch
        {
            NiveauPrix.Garage => article.PrixGarage,
            NiveauPrix.Revendeur => article.PrixRevendeur,
            _ => article.PrixDetail,
        };
        // Un niveau sans prix saisi retombe sur le prix détail.
        return prix > 0 ? prix : article.PrixDetail;
    }

    public static decimal PrixClient(Article article, NiveauPrix niveau, decimal remisePct) =>
        Math.Round(PrixPourNiveau(article, niveau) * (1 - remisePct / 100m), 2, MidpointRounding.AwayFromZero);

    public static string NormaliserCode(string? code) => Catalogue.ArticleService.NormaliserCode(code);

    private static string? Valider(ClientFiche f)
    {
        if (string.IsNullOrWhiteSpace(f.Nom)) return "Indiquez le nom ou la raison sociale du client.";
        if (f.Nom.Trim().Length > 150) return "Le nom est trop long (150 caractères au plus).";
        if (NormaliserCode(f.Code).Length > 20) return "Le code client est trop long (20 caractères au plus).";
        if (f.RemisePct is < 0 or > 100) return "La remise est un pourcentage entre 0 et 100.";
        if (f.PlafondCredit < 0) return "Le plafond de crédit ne peut pas être négatif.";
        if (f.DelaiPaiementJours is < 0 or > 365) return "Le délai de paiement va de 0 à 365 jours.";
        if (!string.IsNullOrWhiteSpace(f.Email) && !f.Email.Contains('@')) return "L'adresse e-mail n'est pas valide.";
        foreach (var v in f.Vehicules)
        {
            if (v.ModeleVehiculeId is null && string.IsNullOrWhiteSpace(v.Immatriculation) && string.IsNullOrWhiteSpace(v.Vin))
                return "Chaque camion du parc doit avoir au moins un modèle, une immatriculation ou un numéro de châssis (VIN).";
            if (v.Annee is < 1950 or > 2100) return "L'année d'un camion va de 1950 à 2100.";
        }
        return null;
    }

    private static bool ConditionsDifferentes(Client c, ClientFiche f) =>
        c.NiveauPrix != f.NiveauPrix || c.RemisePct != f.RemisePct || c.PlafondCredit != f.PlafondCredit ||
        c.DelaiPaiementJours != f.DelaiPaiementJours || c.Bloque != f.Bloque || c.SoldeInitial != f.SoldeInitial;

    private static Dictionary<string, string> Instantane(Client c) => new()
    {
        ["Code"] = c.Code, ["Type"] = c.Type.ToString(), ["Nom"] = c.Nom, ["Téléphone"] = $"{c.Telephone}|{c.Telephone2}",
        ["Adresse"] = $"{c.Adresse}|{c.Ville}", ["Identifiants"] = $"{c.Rc}|{c.Nif}|{c.Nis}|{c.Ai}",
        ["Actif"] = c.Actif ? "actif" : "désactivé",
        ["Parc"] = string.Join("|", c.Vehicules.Select(v => $"{v.ModeleVehiculeId}:{v.ImmatriculationRecherche}:{v.Vin}").Order()),
        ["Favoris"] = string.Join("|", c.Favoris.Select(f => f.ArticleId).Order()),
        // Conditions (audit séparé)
        ["Niveau de prix"] = Libelles.Niveau(c.NiveauPrix), ["Remise"] = $"{c.RemisePct:0.##} %",
        ["Plafond"] = Montant(c.PlafondCredit), ["Délai"] = $"{c.DelaiPaiementJours} j",
        ["Bloqué"] = c.Bloque ? "oui" : "non",
        ["Solde initial"] = Montant(c.SoldeInitial),
    };

    private static string Montant(decimal montant) => TiersAudit.Montant(montant);
}
