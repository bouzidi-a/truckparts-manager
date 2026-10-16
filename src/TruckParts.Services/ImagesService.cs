using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain.Entities;

namespace TruckParts.Services;

/// <summary>
/// Images du magasin (logo, cachet, images des modèles, photos d'articles). Elles vivent dans le dossier Images de chaque
/// PC ; avec un serveur (plusieurs postes), elles sont aussi gardées dans la base : un poste envoie celles qu'il ajoute
/// et reçoit celles des autres (au démarrage, ou la première fois qu'il en a besoin). En base locale, rien ne change.
/// </summary>
public sealed class ImagesService(IDbContextFactory<TruckPartsDbContext> fabrique, AppPaths chemins, ConfigurationBase config)
{
    private readonly ConcurrentDictionary<string, bool> _absentes = new(StringComparer.OrdinalIgnoreCase);

    public bool Partagees => config.Mode == ModeBase.Serveur;

    public string Chemin(string nom) => Path.Combine(chemins.DossierImages, Path.GetFileName(nom));

    /// <summary>Après la copie d'une image dans le dossier Images : la met à disposition des autres postes.</summary>
    public void Publier(string nom)
    {
        if (!Partagees) return;
        var chemin = Chemin(nom);
        if (!File.Exists(chemin)) return;
        using var db = fabrique.CreateDbContext();
        var image = db.Images.SingleOrDefault(i => i.Nom == Path.GetFileName(nom));
        if (image is null) db.Images.Add(image = new ImagePartagee { Nom = Path.GetFileName(nom) });
        image.Contenu = File.ReadAllBytes(chemin);
        image.ModifieeLeUtc = DateTime.UtcNow;
        db.SaveChanges();
        _absentes.TryRemove(image.Nom, out _);
    }

    /// <summary>Le nom est déjà pris, ici ou par un autre poste.</summary>
    public bool Existe(string nom)
    {
        if (File.Exists(Chemin(nom))) return true;
        if (!Partagees) return false;
        using var db = fabrique.CreateDbContext();
        return db.Images.Any(i => i.Nom == Path.GetFileName(nom));
    }

    /// <summary>Chemin local de l'image ; si un autre poste l'a ajoutée, elle est d'abord rapatriée.</summary>
    public string Assurer(string nom)
    {
        var chemin = Chemin(nom);
        if (!Partagees || File.Exists(chemin) || _absentes.ContainsKey(nom)) return chemin;
        try
        {
            using var db = fabrique.CreateDbContext();
            var contenu = db.Images.Where(i => i.Nom == Path.GetFileName(nom)).Select(i => i.Contenu).SingleOrDefault();
            if (contenu is null) _absentes[nom] = true;
            else File.WriteAllBytes(chemin, contenu);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or DbUpdateException)
        {
            // Image manquante : le document s'imprime sans elle.
        }
        return chemin;
    }

    /// <summary>Au démarrage, en réseau : envoie les images de ce PC qui manquent sur le serveur et reçoit celles qui manquent ici.</summary>
    public async Task<(int Envoyees, int Recues)> SynchroniserAsync()
    {
        if (!Partagees) return (0, 0);
        await using var db = await fabrique.CreateDbContextAsync();
        var surServeur = (await db.Images.Select(i => i.Nom).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var locales = Directory.EnumerateFiles(chemins.DossierImages).Select(Path.GetFileName).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

        var envoyees = 0;
        foreach (var nom in locales.Where(n => !surServeur.Contains(n)))
        {
            db.Images.Add(new ImagePartagee { Nom = nom, Contenu = await File.ReadAllBytesAsync(Chemin(nom)), ModifieeLeUtc = DateTime.UtcNow });
            envoyees++;
        }
        if (envoyees > 0) await db.SaveChangesAsync();

        var recues = 0;
        foreach (var nom in surServeur.Where(n => !locales.Contains(n)))
        {
            var contenu = await db.Images.Where(i => i.Nom == nom).Select(i => i.Contenu).SingleAsync();
            await File.WriteAllBytesAsync(Chemin(nom), contenu);
            recues++;
        }
        _absentes.Clear();
        return (envoyees, recues);
    }
}
