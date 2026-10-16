using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services;

/// <summary>Ce que contient déjà la base du serveur (avant d'y copier les données de ce PC).</summary>
public sealed record EtatServeur(long Articles, long Clients, long Documents, long Utilisateurs)
{
    public bool Vide => Articles == 0 && Clients <= 1 && Documents == 0 && Utilisateurs == 0;
}

public sealed record PosteConnecte(string Nom, string? Adresse, DateTime? DepuisUtc);

/// <summary>
/// Plusieurs postes (docs/13) : préparer la base du serveur, y copier les données du PC principal (une seule fois, au
/// passage en réseau), et voir quels postes sont connectés.
/// </summary>
public sealed class ReseauService(
    AppPaths chemins,
    ConfigurationBase configActuelle,
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    SauvegardeService sauvegardes,
    AuditService audit)
{
    /// <summary>Crée ou met à jour les tables sur le serveur, puis dit ce qu'il contient déjà.</summary>
    public static async Task<EtatServeur> PreparerServeurAsync(ConfigurationBase serveur)
    {
        await using var db = new TruckPartsDbContext(ConnexionBase.OptionsPostgres(serveur.ChaineNpgsql(15)));
        await Task.Run(() => DatabaseInitializer.Initialiser(db));
        return new EtatServeur(await db.Articles.LongCountAsync(), await db.Clients.LongCountAsync(), await db.Documents.LongCountAsync(),
            await db.Utilisateurs.LongCountAsync());
    }

    /// <summary>
    /// Copie toutes les données de ce PC (base locale) vers le serveur. Une sauvegarde locale est faite avant ; les
    /// données déjà sur le serveur sont remplacées. Ensuite, ce PC (et les autres) travaillent sur le serveur.
    /// </summary>
    public async Task<Resultat<BilanCopie>> CopierVersServeurAsync(ConfigurationBase serveur, IProgress<string>? progres = null)
    {
        if (!session.Peut(Permissions.ParametresModifier) || !session.Peut(Permissions.SauvegardeGerer))
            return Resultat<BilanCopie>.Echec("Il faut les droits « paramètres » et « sauvegarde » pour passer le magasin en réseau.");
        if (configActuelle.Mode != ModeBase.Local) return Resultat<BilanCopie>.Echec("Ce PC travaille déjà sur le serveur.");
        if (serveur.Mode != ModeBase.Serveur) return Resultat<BilanCopie>.Echec("Indiquez le serveur.");

        progres?.Report("Sauvegarde de la base de ce PC…");
        var securite = await sauvegardes.CreerAsync("avant passage en réseau");
        progres?.Report("Préparation du serveur…");
        await PreparerServeurAsync(serveur);

        await using var source = await fabrique.CreateDbContextAsync();
        await using var cible = new TruckPartsDbContext(ConnexionBase.OptionsPostgres(serveur.ChaineNpgsql(15)));
        var bilan = await CopieBase.CopierAsync(source, cible, progres);
        var avant = await CopieBase.CompterAsync(source);
        var apres = await CopieBase.CompterAsync(cible);
        var ecarts = avant.Where(t => apres.GetValueOrDefault(t.Key) != t.Value).Select(t => t.Key).ToList();
        if (ecarts.Count > 0)
            return Resultat<BilanCopie>.Echec($"La copie n'est pas complète ({string.Join(", ", ecarts)}). Ce PC reste sur sa base locale.");

        // Trace sur le serveur (c'est là que le journal continue).
        cible.JournalAudit.Add(new JournalAudit
        {
            DateUtc = DateTime.UtcNow, UtilisateurId = session.UtilisateurId, NomUtilisateur = session.NomUtilisateur, Poste = AuditService.Poste,
            Action = AuditActions.PassageReseau, Entite = "Base", Details = $"{bilan.Lignes} lignes copiées depuis {AuditService.Poste} ; sauvegarde locale {Path.GetFileName(securite)}",
        });
        await cible.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.PassageReseau, "Base", null, $"vers {serveur.Hote}:{serveur.Port}/{serveur.Base}");
        return Resultat<BilanCopie>.Succes(bilan);
    }

    /// <summary>Postes qui ont l'application ouverte sur le serveur (aucun en base locale).</summary>
    public async Task<IReadOnlyList<PosteConnecte>> PostesConnectesAsync()
    {
        if (configActuelle.Mode != ModeBase.Serveur) return [];
        await using var db = await fabrique.CreateDbContextAsync();
        var connexion = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        await using var commande = connexion.CreateCommand();
        commande.CommandText = "SELECT application_name, host(client_addr), MIN(backend_start) FROM pg_stat_activity " +
                               "WHERE datname = current_database() AND application_name LIKE 'TruckParts %' GROUP BY application_name, client_addr ORDER BY 1";
        var postes = new List<PosteConnecte>();
        await using var lecteur = await commande.ExecuteReaderAsync();
        while (await lecteur.ReadAsync())
            postes.Add(new PosteConnecte(lecteur.GetString(0)["TruckParts ".Length..], lecteur.IsDBNull(1) ? null : lecteur.GetString(1),
                lecteur.IsDBNull(2) ? null : lecteur.GetFieldValue<DateTimeOffset>(2).UtcDateTime));
        return postes;
    }

    public string DescriptionBase => configActuelle.Mode == ModeBase.Serveur
        ? $"Serveur {configActuelle.Hote}:{configActuelle.Port}, base « {configActuelle.Base} »{(configActuelle.EstServeur ? " — ce PC est le serveur" : "")}"
        : $"Base locale de ce PC : {chemins.CheminBase}";
}
