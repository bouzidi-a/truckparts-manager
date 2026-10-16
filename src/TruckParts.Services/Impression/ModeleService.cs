using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Impression;

public sealed record ModeleResume(int Id, string Nom, TypeModele Type, bool ParDefaut, int VersionCourante, string Depart, DateTime ModifieLeUtc, string ModifiePar)
{
    public string TypeLibelle => ModelesDepart.NomType(Type);
}

public sealed record ModeleOuvert(ModeleResume Modele, int VersionId, ModeleContenu Contenu);

public sealed record VersionResume(int Id, int Numero, DateTime CreeLeUtc, string NomUtilisateur);

/// <summary>Un modèle prêt à imprimer : la version (gardée par le document) et son contenu.</summary>
public sealed record ModelePourImpression(int VersionId, string Nom, ModeleContenu Contenu);

/// <summary>Lecture et écriture du contenu d'un modèle en JSON (énumérations en texte, lisibles).</summary>
public static class ModeleJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string Ecrire(ModeleContenu contenu) => JsonSerializer.Serialize(contenu, Options);

    public static ModeleContenu Lire(string json) => JsonSerializer.Deserialize<ModeleContenu>(json, Options) ?? new ModeleContenu();

    /// <summary>Copie complète (annuler / rétablir dans l'éditeur, duplication).</summary>
    public static ModeleContenu Copier(ModeleContenu contenu) => Lire(Ecrire(contenu));
}

/// <summary>
/// Modèles de documents A4 (docs/11 §6, §9) : plusieurs par type, un par défaut, chaque enregistrement crée une
/// version (les documents imprimés gardent la leur), galerie de départ, export / import d'un fichier.
/// Toute modification exige le droit « modeles.modifier » et est écrite au journal d'audit.
/// </summary>
public sealed class ModeleService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    ParametresService parametres,
    AppPaths chemins,
    TimeProvider horloge,
    ImagesService? images = null)
{
    public const string ExtensionFichier = ".tpmodele";
    private const string FormatFichier = "truckparts-modele";
    private static readonly string[] ExtensionsImages = [".png", ".jpg", ".jpeg", ".bmp"];

    // ---------- Lecture ----------

    public async Task<IReadOnlyList<ModeleResume>> ListerAsync(TypeModele? type = null)
    {
        await InitialiserAsync();
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.ModelesDocuments.AsNoTracking().Where(m => m.Actif);
        if (type is { } t) requete = requete.Where(m => m.Type == t);
        var modeles = await requete.ToListAsync();
        var ids = modeles.Select(m => m.Id).ToList();
        var versions = await db.ModelesVersions.AsNoTracking().Where(v => ids.Contains(v.ModeleId))
            .Select(v => new ModeleVersion { ModeleId = v.ModeleId, Numero = v.Numero, CreeLeUtc = v.CreeLeUtc, NomUtilisateur = v.NomUtilisateur })
            .ToListAsync();
        return modeles
            .Select(m => Resume(m, versions.Where(v => v.ModeleId == m.Id).MaxBy(v => v.Numero)))
            .OrderBy(m => m.Type).ThenByDescending(m => m.ParDefaut).ThenBy(m => m.Nom).ToList();
    }

    public async Task<ModeleOuvert?> LireAsync(int modeleId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var m = await db.ModelesDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == modeleId && x.Actif);
        if (m is null) return null;
        var v = await db.ModelesVersions.AsNoTracking().Where(x => x.ModeleId == m.Id).OrderByDescending(x => x.Numero).FirstAsync();
        return new ModeleOuvert(Resume(m, v), v.Id, ModeleJson.Lire(v.Contenu));
    }

    public async Task<IReadOnlyList<VersionResume>> HistoriqueAsync(int modeleId)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        return await db.ModelesVersions.AsNoTracking().Where(v => v.ModeleId == modeleId).OrderByDescending(v => v.Numero)
            .Select(v => new VersionResume(v.Id, v.Numero, v.CreeLeUtc, v.NomUtilisateur)).ToListAsync();
    }

    /// <summary>
    /// Le modèle à utiliser pour imprimer : la version gardée par le document si elle existe (réimpression à l'identique),
    /// sinon le modèle choisi, sinon celui par défaut du type.
    /// </summary>
    public async Task<ModelePourImpression> PourImpressionAsync(TypeModele type, int? versionId = null, int? modeleId = null)
    {
        await InitialiserAsync();
        await using var db = await fabrique.CreateDbContextAsync();
        if (versionId is { } vid && await db.ModelesVersions.AsNoTracking().Include(v => v.Modele).SingleOrDefaultAsync(v => v.Id == vid) is { } gardee)
            return new ModelePourImpression(gardee.Id, $"{gardee.Modele.Nom} (version {gardee.Numero})", ModeleJson.Lire(gardee.Contenu));

        var modele = (modeleId is { } mid ? await db.ModelesDocuments.AsNoTracking().SingleOrDefaultAsync(m => m.Id == mid && m.Actif && m.Type == type) : null)
            ?? await db.ModelesDocuments.AsNoTracking().Where(m => m.Type == type && m.Actif).OrderByDescending(m => m.ParDefaut).ThenBy(m => m.Id).FirstAsync();
        var version = await db.ModelesVersions.AsNoTracking().Where(v => v.ModeleId == modele.Id).OrderByDescending(v => v.Numero).FirstAsync();
        return new ModelePourImpression(version.Id, modele.Nom, ModeleJson.Lire(version.Contenu));
    }

    // ---------- Écriture ----------

    /// <summary>Nouveau modèle depuis la galerie de départ (Classique, Moderne, Compact).</summary>
    /// <param name="couleur">Couleur principale du nouveau modèle ; vide = celle des réglages d'impression.</param>
    public async Task<Resultat<int>> CreerAsync(string nom, TypeModele type, string depart, string? couleur = null)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat<int>.Echec(PasLeDroit);
        var reglages = await parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        if (!string.IsNullOrWhiteSpace(couleur)) reglages.CouleurPrincipale = couleur.Trim();
        return await AjouterAsync(nom, type, depart, ModelesDepart.Creer(type, depart, reglages), AuditActions.ModeleCree);
    }

    public async Task<Resultat<int>> DupliquerAsync(int modeleId, string nom)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat<int>.Echec(PasLeDroit);
        var source = await LireAsync(modeleId);
        if (source is null) return Resultat<int>.Echec("Modèle introuvable.");
        return await AjouterAsync(nom, source.Modele.Type, source.Modele.Depart, source.Contenu, AuditActions.ModeleCree, $"copie de « {source.Modele.Nom} »");
    }

    public async Task<Resultat> RenommerAsync(int modeleId, string nom)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat.Echec(PasLeDroit);
        await using var db = await fabrique.CreateDbContextAsync();
        var m = await db.ModelesDocuments.SingleOrDefaultAsync(x => x.Id == modeleId && x.Actif);
        if (m is null) return Resultat.Echec("Modèle introuvable.");
        var propre = nom?.Trim() ?? "";
        if (await NomRefuseAsync(db, propre, m.Type, m.Id) is { } refus) return Resultat.Echec(refus);
        var ancien = m.Nom;
        m.Nom = propre;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ModeleModifie, "ModeleDocument", m.Id.ToString(), $"renommé « {ancien} » → « {propre} »");
        return Resultat.Succes;
    }

    /// <summary>Retire le modèle de la liste (pas le dernier de son type) ; ses versions restent pour les réimpressions.</summary>
    public async Task<Resultat> SupprimerAsync(int modeleId)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat.Echec(PasLeDroit);
        await using var db = await fabrique.CreateDbContextAsync();
        var m = await db.ModelesDocuments.SingleOrDefaultAsync(x => x.Id == modeleId && x.Actif);
        if (m is null) return Resultat.Echec("Modèle introuvable.");
        var autres = await db.ModelesDocuments.Where(x => x.Type == m.Type && x.Actif && x.Id != m.Id).OrderBy(x => x.Id).ToListAsync();
        if (autres.Count == 0) return Resultat.Echec($"C'est le seul modèle « {ModelesDepart.NomType(m.Type)} » : il ne peut pas être supprimé.");
        m.Actif = false;
        if (m.ParDefaut)
        {
            m.ParDefaut = false;
            autres[0].ParDefaut = true;
        }
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ModeleSupprime, "ModeleDocument", m.Id.ToString(), m.Nom);
        return Resultat.Succes;
    }

    public async Task<Resultat> DefinirParDefautAsync(int modeleId)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat.Echec(PasLeDroit);
        await using var db = await fabrique.CreateDbContextAsync();
        var m = await db.ModelesDocuments.SingleOrDefaultAsync(x => x.Id == modeleId && x.Actif);
        if (m is null) return Resultat.Echec("Modèle introuvable.");
        foreach (var autre in await db.ModelesDocuments.Where(x => x.Type == m.Type && x.ParDefaut).ToListAsync()) autre.ParDefaut = false;
        m.ParDefaut = true;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ModeleModifie, "ModeleDocument", m.Id.ToString(), $"« {m.Nom} » devient le modèle par défaut");
        return Resultat.Succes;
    }

    /// <summary>Enregistre le dessin : crée une nouvelle version (les documents déjà imprimés gardent la leur).</summary>
    public async Task<Resultat<int>> EnregistrerAsync(int modeleId, ModeleContenu contenu, string? details = null)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat<int>.Echec(PasLeDroit);
        await using var db = await fabrique.CreateDbContextAsync();
        var m = await db.ModelesDocuments.SingleOrDefaultAsync(x => x.Id == modeleId && x.Actif);
        if (m is null) return Resultat<int>.Echec("Modèle introuvable.");
        var json = ModeleJson.Ecrire(contenu);
        var derniere = await db.ModelesVersions.Where(v => v.ModeleId == m.Id).OrderByDescending(v => v.Numero).FirstOrDefaultAsync();
        if (derniere is not null && derniere.Contenu == json) return Resultat<int>.Succes(derniere.Numero);

        m.VersionCourante++;
        db.ModelesVersions.Add(new ModeleVersion
        {
            ModeleId = m.Id, Numero = m.VersionCourante, Contenu = json, NomUtilisateur = session.NomUtilisateur,
            CreeLeUtc = horloge.GetUtcNow().UtcDateTime,
        });
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ModeleModifie, "ModeleDocument", m.Id.ToString(),
            $"« {m.Nom} » version {m.VersionCourante}" + (string.IsNullOrWhiteSpace(details) ? "" : $" — {details}"));
        return Resultat<int>.Succes(m.VersionCourante);
    }

    /// <summary>Revient au dessin d'origine du modèle de départ (enregistré comme nouvelle version).</summary>
    public async Task<Resultat<int>> ReinitialiserAsync(int modeleId)
    {
        var m = await LireAsync(modeleId);
        if (m is null) return Resultat<int>.Echec("Modèle introuvable.");
        var reglages = await parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        return await EnregistrerAsync(modeleId, ModelesDepart.Creer(m.Modele.Type, m.Modele.Depart, reglages), $"retour au dessin d'origine {m.Modele.Depart}");
    }

    /// <summary>Remet une ancienne version en service (enregistrée comme nouvelle version).</summary>
    public async Task<Resultat<int>> RestaurerVersionAsync(int modeleId, int numero)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var v = await db.ModelesVersions.AsNoTracking().SingleOrDefaultAsync(x => x.ModeleId == modeleId && x.Numero == numero);
        if (v is null) return Resultat<int>.Echec("Version introuvable.");
        return await EnregistrerAsync(modeleId, ModeleJson.Lire(v.Contenu), $"reprise de la version {numero}");
    }

    // ---------- Images ----------

    /// <summary>Copie une image (logo, cachet, signature, papier à en-tête) dans le dossier Images ; renvoie son nom.</summary>
    public Resultat<string> ImporterImage(string cheminSource)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat<string>.Echec(PasLeDroit);
        var extension = Path.GetExtension(cheminSource).ToLowerInvariant();
        if (!ExtensionsImages.Contains(extension)) return Resultat<string>.Echec("Format d'image non pris en charge (PNG, JPG ou BMP).");
        if (!File.Exists(cheminSource)) return Resultat<string>.Echec("Fichier introuvable.");
        var nom = NomLibre(Path.GetFileNameWithoutExtension(cheminSource), extension);
        File.Copy(cheminSource, Path.Combine(chemins.DossierImages, nom));
        images?.Publier(nom);
        return Resultat<string>.Succes(nom);
    }

    public string CheminImage(string nomFichier) => images?.Assurer(nomFichier) ?? Path.Combine(chemins.DossierImages, Path.GetFileName(nomFichier));

    // ---------- Export / import ----------

    private sealed class FichierModele
    {
        public string Format { get; set; } = "";
        public int Version { get; set; } = 1;
        public string Nom { get; set; } = "";
        public TypeModele Type { get; set; }
        public string Depart { get; set; } = ModelesDepart.Classique;
        public DateTime ExporteLeUtc { get; set; }
        public ModeleContenu Contenu { get; set; } = new();

        /// <summary>Images utilisées (nom de fichier → contenu en base 64), pour copier le modèle sur un autre poste.</summary>
        public Dictionary<string, string> Images { get; set; } = [];
    }

    /// <summary>Le modèle (dernière version) et ses images dans un seul fichier texte.</summary>
    public async Task<Resultat<string>> ExporterAsync(int modeleId)
    {
        var m = await LireAsync(modeleId);
        if (m is null) return Resultat<string>.Echec("Modèle introuvable.");
        var fichier = new FichierModele
        {
            Format = FormatFichier, Nom = m.Modele.Nom, Type = m.Modele.Type, Depart = m.Modele.Depart, Contenu = m.Contenu, ExporteLeUtc = horloge.GetUtcNow().UtcDateTime,
        };
        foreach (var image in ImagesUtilisees(m.Contenu))
        {
            var chemin = CheminImage(image);
            if (File.Exists(chemin)) fichier.Images[image] = Convert.ToBase64String(await File.ReadAllBytesAsync(chemin));
        }
        return Resultat<string>.Succes(JsonSerializer.Serialize(fichier, ModeleJson.Options));
    }

    public async Task<Resultat<int>> ImporterAsync(string contenuFichier, string? nom = null)
    {
        if (!session.Peut(Permissions.ModelesModifier)) return Resultat<int>.Echec(PasLeDroit);
        FichierModele? fichier;
        try
        {
            fichier = JsonSerializer.Deserialize<FichierModele>(contenuFichier, ModeleJson.Options);
        }
        catch (JsonException)
        {
            fichier = null;
        }
        if (fichier is null || fichier.Format != FormatFichier || fichier.Contenu is null)
            return Resultat<int>.Echec("Ce fichier n'est pas un modèle TruckParts.");
        if (fichier.Version > 1 || fichier.Contenu.Format > new ModeleContenu().Format)
            return Resultat<int>.Echec("Ce modèle vient d'une version plus récente de l'application : mettez l'application à jour.");

        // Images : on garde celles déjà présentes à l'identique, sinon on les copie sous un nom libre.
        var renommees = new Dictionary<string, string>();
        foreach (var (image, base64) in fichier.Images)
        {
            var nomPropre = Path.GetFileName(image);
            byte[] octets;
            try
            {
                octets = Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                continue;
            }
            var extension = Path.GetExtension(nomPropre).ToLowerInvariant();
            if (!ExtensionsImages.Contains(extension)) continue;
            var cible = CheminImage(nomPropre);
            if (File.Exists(cible) && (await File.ReadAllBytesAsync(cible)).AsSpan().SequenceEqual(octets)) continue;
            var libre = File.Exists(cible) ? NomLibre(Path.GetFileNameWithoutExtension(nomPropre), extension) : nomPropre;
            await File.WriteAllBytesAsync(CheminImage(libre), octets);
            if (libre != nomPropre) renommees[nomPropre] = libre;
        }
        foreach (var e in fichier.Contenu.Elements)
            if (e.Fichier is { } f && renommees.TryGetValue(f, out var nouveau)) e.Fichier = nouveau;
        if (fichier.Contenu.Page.FondDePage is { } fond && renommees.TryGetValue(fond, out var nouveauFond)) fichier.Contenu.Page.FondDePage = nouveauFond;

        await using var db = await fabrique.CreateDbContextAsync();
        var nomFinal = string.IsNullOrWhiteSpace(nom) ? fichier.Nom : nom.Trim();
        var essai = nomFinal;
        for (var i = 2; await NomRefuseAsync(db, essai, fichier.Type, null) is not null && i < 100; i++) essai = $"{nomFinal} ({i})";
        return await AjouterAsync(essai, fichier.Type, ModelesDepart.Noms.Contains(fichier.Depart) ? fichier.Depart : ModelesDepart.Classique,
            fichier.Contenu, AuditActions.ModeleImporte);
    }

    public static IEnumerable<string> ImagesUtilisees(ModeleContenu contenu) =>
        contenu.Elements.Where(e => e.Type == TypeElement.Image).Select(e => e.Fichier)
            .Append(contenu.Page.FondDePage)
            .Where(f => !string.IsNullOrWhiteSpace(f) && !f!.Contains('{'))
            .Select(f => Path.GetFileName(f!)).Distinct();

    // ---------- Interne ----------

    private const string PasLeDroit = "Vous n'avez pas le droit de modifier les modèles d'impression.";

    /// <summary>
    /// Au premier usage : un modèle par type de document, dessiné d'après les réglages du premier éditeur (étape 4)
    /// pour que la facture du magasin ne change pas d'allure.
    /// </summary>
    public async Task InitialiserAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var existants = await db.ModelesDocuments.Where(m => m.Actif).Select(m => m.Type).Distinct().ToListAsync();
        var manquants = Enum.GetValues<TypeModele>().Except(existants).ToList();
        if (manquants.Count == 0) return;
        var reglages = await parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        var depart = ModelesDepart.Noms.Contains(reglages.Modele) ? reglages.Modele : ModelesDepart.Classique;
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        foreach (var type in manquants)
        {
            var m = new ModeleDocument { Nom = $"{ModelesDepart.NomType(type)} — {depart}", Type = type, ParDefaut = true, Depart = depart, VersionCourante = 1, CreeLeUtc = maintenant };
            db.ModelesDocuments.Add(m);
            db.ModelesVersions.Add(new ModeleVersion
            {
                Modele = m, Numero = 1, Contenu = ModeleJson.Ecrire(ModelesDepart.Creer(type, depart, reglages)), NomUtilisateur = "système", CreeLeUtc = maintenant,
            });
        }
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Deux écrans ont initialisé en même temps : l'autre a déjà créé les modèles.
        }
    }

    private async Task<Resultat<int>> AjouterAsync(string nom, TypeModele type, string depart, ModeleContenu contenu, string action, string? details = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var propre = nom?.Trim() ?? "";
        if (await NomRefuseAsync(db, propre, type, null) is { } refus) return Resultat<int>.Echec(refus);
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var premier = !await db.ModelesDocuments.AnyAsync(m => m.Type == type && m.Actif);
        var m = new ModeleDocument { Nom = propre, Type = type, Depart = depart, ParDefaut = premier, VersionCourante = 1, CreeLeUtc = maintenant };
        db.ModelesDocuments.Add(m);
        db.ModelesVersions.Add(new ModeleVersion { Modele = m, Numero = 1, Contenu = ModeleJson.Ecrire(contenu), NomUtilisateur = session.NomUtilisateur, CreeLeUtc = maintenant });
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(action, "ModeleDocument", m.Id.ToString(), $"« {propre} » ({ModelesDepart.NomType(type)})" + (details is null ? "" : $", {details}"));
        return Resultat<int>.Succes(m.Id);
    }

    private static async Task<string?> NomRefuseAsync(TruckPartsDbContext db, string nom, TypeModele type, int? sauf)
    {
        if (nom.Length == 0) return "Donnez un nom au modèle.";
        if (nom.Length > 80) return "Nom trop long (80 caractères au plus).";
        var pris = await db.ModelesDocuments.AnyAsync(m => m.Type == type && m.Actif && m.Nom == nom && m.Id != (sauf ?? 0));
        return pris ? $"Un modèle « {nom} » existe déjà pour ce type de document." : null;
    }

    private string NomLibre(string base_, string extension)
    {
        var propre = new string(base_.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        if (propre.Length == 0) propre = "image";
        if (propre.Length > 40) propre = propre[..40];
        var nom = propre + extension;
        for (var i = 2; images?.Existe(nom) ?? File.Exists(Path.Combine(chemins.DossierImages, nom)); i++) nom = $"{propre}_{i}{extension}";
        return nom;
    }

    private static ModeleResume Resume(ModeleDocument m, ModeleVersion? v) =>
        new(m.Id, m.Nom, m.Type, m.ParDefaut, m.VersionCourante, m.Depart, v?.CreeLeUtc ?? m.CreeLeUtc, v?.NomUtilisateur ?? "");
}
