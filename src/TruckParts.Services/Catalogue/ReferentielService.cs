using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Catalogue;

public sealed record FamilleResume(int Id, string Nom, int? ParentId, string? ParentNom, int NombreArticles)
{
    /// <summary>« Freinage » ou « Freinage › Plaquettes ».</summary>
    public string NomComplet => ParentNom is null ? Nom : $"{ParentNom} › {Nom}";
    public bool EstSousFamille => ParentId is not null;
}

public sealed record MarqueResume(int Id, string Nom, int NombreArticles);

public sealed record MarqueVehiculeResume(int Id, string Nom, int NombreModeles);

public sealed record ModeleResume(int Id, int MarqueVehiculeId, string MarqueNom, string Nom, string? Moteur, string? Puissance)
{
    public string NomComplet => string.IsNullOrWhiteSpace(Moteur) ? $"{MarqueNom} {Nom}" : $"{MarqueNom} {Nom} ({Moteur})";
}

/// <summary>Familles, marques fabricants, marques et modèles de camions (droit « articles.gerer » pour modifier).</summary>
public sealed class ReferentielService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit)
{
    private const string Refus = "Vous n'avez pas le droit de modifier les familles, marques et véhicules.";
    private const int LongueurNom = 80;

    // ---------- Familles ----------

    /// <summary>Familles puis leurs sous-familles, triées par nom.</summary>
    public async Task<IReadOnlyList<FamilleResume>> ListerFamillesAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var familles = await db.Familles.AsNoTracking()
            .Select(f => new FamilleResume(f.Id, f.Nom, f.ParentId, f.Parent != null ? f.Parent.Nom : null,
                db.Articles.Count(a => a.FamilleId == f.Id)))
            .ToListAsync();
        return familles
            .OrderBy(f => f.ParentNom ?? f.Nom, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(f => f.ParentId is null ? 0 : 1)
            .ThenBy(f => f.Nom, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Resultat<int>> CreerFamilleAsync(string nom, int? parentId)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        if (VerifierNom(nom, "la famille") is { } erreur) return Resultat<int>.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        if (parentId is not null)
        {
            var parent = await db.Familles.SingleOrDefaultAsync(f => f.Id == parentId);
            if (parent is null) return Resultat<int>.Echec("Famille mère introuvable.");
            if (parent.ParentId is not null) return Resultat<int>.Echec("Une sous-famille ne peut pas contenir d'autres sous-familles.");
        }
        var n = nom.Trim();
        var existants = await db.Familles.Where(f => f.ParentId == parentId).Select(f => f.Nom).ToListAsync();
        if (existants.Any(e => string.Equals(e, n, StringComparison.CurrentCultureIgnoreCase)))
            return Resultat<int>.Echec($"La famille « {n} » existe déjà à cet endroit.");

        var famille = new Famille { Nom = n, ParentId = parentId };
        db.Familles.Add(famille);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "Famille", famille.Id.ToString(), $"Création : {n}");
        return Resultat<int>.Succes(famille.Id);
    }

    public async Task<Resultat> RenommerFamilleAsync(int id, string nom)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);
        if (VerifierNom(nom, "la famille") is { } erreur) return Resultat.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        var famille = await db.Familles.SingleOrDefaultAsync(f => f.Id == id);
        if (famille is null) return Resultat.Echec("Famille introuvable.");
        var n = nom.Trim();
        var existants = await db.Familles.Where(f => f.ParentId == famille.ParentId && f.Id != id).Select(f => f.Nom).ToListAsync();
        if (existants.Any(e => string.Equals(e, n, StringComparison.CurrentCultureIgnoreCase)))
            return Resultat.Echec($"La famille « {n} » existe déjà à cet endroit.");

        var ancien = famille.Nom;
        famille.Nom = n;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "Famille", id.ToString(), $"{ancien} → {n}");
        return Resultat.Succes;
    }

    public async Task<Resultat> SupprimerFamilleAsync(int id)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);

        await using var db = await fabrique.CreateDbContextAsync();
        var famille = await db.Familles.SingleOrDefaultAsync(f => f.Id == id);
        if (famille is null) return Resultat.Echec("Famille introuvable.");
        if (await db.Familles.AnyAsync(f => f.ParentId == id))
            return Resultat.Echec("Cette famille a des sous-familles : supprimez-les ou déplacez-les d'abord.");
        var nombre = await db.Articles.CountAsync(a => a.FamilleId == id);
        if (nombre > 0)
            return Resultat.Echec($"{nombre} article(s) utilisent cette famille : changez-les de famille d'abord.");

        db.Familles.Remove(famille);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "Famille", id.ToString(), $"Suppression : {famille.Nom}");
        return Resultat.Succes;
    }

    // ---------- Marques fabricants ----------

    public async Task<IReadOnlyList<MarqueResume>> ListerMarquesFabricantsAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var marques = await db.MarquesFabricants.AsNoTracking()
            .Select(m => new MarqueResume(m.Id, m.Nom, db.Articles.Count(a => a.MarqueFabricantId == m.Id)))
            .ToListAsync();
        return marques.OrderBy(m => m.Nom, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<Resultat<int>> CreerMarqueFabricantAsync(string nom)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        if (VerifierNom(nom, "la marque") is { } erreur) return Resultat<int>.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        var n = nom.Trim();
        if (await db.MarquesFabricants.AnyAsync(m => m.Nom == n))
            return Resultat<int>.Echec($"La marque « {n} » existe déjà.");
        var marque = new MarqueFabricant { Nom = n };
        db.MarquesFabricants.Add(marque);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "MarqueFabricant", marque.Id.ToString(), $"Création : {n}");
        return Resultat<int>.Succes(marque.Id);
    }

    public async Task<Resultat> RenommerMarqueFabricantAsync(int id, string nom)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);
        if (VerifierNom(nom, "la marque") is { } erreur) return Resultat.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        var marque = await db.MarquesFabricants.SingleOrDefaultAsync(m => m.Id == id);
        if (marque is null) return Resultat.Echec("Marque introuvable.");
        var n = nom.Trim();
        if (await db.MarquesFabricants.AnyAsync(m => m.Nom == n && m.Id != id))
            return Resultat.Echec($"La marque « {n} » existe déjà.");
        var ancien = marque.Nom;
        marque.Nom = n;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "MarqueFabricant", id.ToString(), $"{ancien} → {n}");
        return Resultat.Succes;
    }

    public async Task<Resultat> SupprimerMarqueFabricantAsync(int id)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);

        await using var db = await fabrique.CreateDbContextAsync();
        var marque = await db.MarquesFabricants.SingleOrDefaultAsync(m => m.Id == id);
        if (marque is null) return Resultat.Echec("Marque introuvable.");
        var nombre = await db.Articles.CountAsync(a => a.MarqueFabricantId == id);
        if (nombre > 0) return Resultat.Echec($"{nombre} article(s) utilisent cette marque : changez-les d'abord.");
        db.MarquesFabricants.Remove(marque);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "MarqueFabricant", id.ToString(), $"Suppression : {marque.Nom}");
        return Resultat.Succes;
    }

    // ---------- Marques et modèles de camions ----------

    public async Task<IReadOnlyList<MarqueVehiculeResume>> ListerMarquesVehiculesAsync()
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var marques = await db.MarquesVehicules.AsNoTracking()
            .Select(m => new MarqueVehiculeResume(m.Id, m.Nom, m.Modeles.Count))
            .ToListAsync();
        return marques.OrderBy(m => m.Nom, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<Resultat<int>> CreerMarqueVehiculeAsync(string nom)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        if (VerifierNom(nom, "la marque") is { } erreur) return Resultat<int>.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        var n = nom.Trim();
        if (await db.MarquesVehicules.AnyAsync(m => m.Nom == n))
            return Resultat<int>.Echec($"La marque « {n} » existe déjà.");
        var marque = new MarqueVehicule { Nom = n };
        db.MarquesVehicules.Add(marque);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "MarqueVehicule", marque.Id.ToString(), $"Création : {n}");
        return Resultat<int>.Succes(marque.Id);
    }

    public async Task<Resultat> RenommerMarqueVehiculeAsync(int id, string nom)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);
        if (VerifierNom(nom, "la marque") is { } erreur) return Resultat.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        var marque = await db.MarquesVehicules.SingleOrDefaultAsync(m => m.Id == id);
        if (marque is null) return Resultat.Echec("Marque introuvable.");
        var n = nom.Trim();
        if (await db.MarquesVehicules.AnyAsync(m => m.Nom == n && m.Id != id))
            return Resultat.Echec($"La marque « {n} » existe déjà.");
        var ancien = marque.Nom;
        marque.Nom = n;
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "MarqueVehicule", id.ToString(), $"{ancien} → {n}");
        return Resultat.Succes;
    }

    public async Task<Resultat> SupprimerMarqueVehiculeAsync(int id)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);

        await using var db = await fabrique.CreateDbContextAsync();
        var marque = await db.MarquesVehicules.SingleOrDefaultAsync(m => m.Id == id);
        if (marque is null) return Resultat.Echec("Marque introuvable.");
        if (await db.ModelesVehicules.AnyAsync(m => m.MarqueVehiculeId == id))
            return Resultat.Echec("Cette marque a des modèles : supprimez-les d'abord.");
        db.MarquesVehicules.Remove(marque);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "MarqueVehicule", id.ToString(), $"Suppression : {marque.Nom}");
        return Resultat.Succes;
    }

    /// <summary>Modèles d'une marque (ou de toutes les marques si <paramref name="marqueVehiculeId"/> est vide).</summary>
    public async Task<IReadOnlyList<ModeleResume>> ListerModelesAsync(int? marqueVehiculeId = null)
    {
        await using var db = await fabrique.CreateDbContextAsync();
        var requete = db.ModelesVehicules.AsNoTracking();
        if (marqueVehiculeId is not null) requete = requete.Where(m => m.MarqueVehiculeId == marqueVehiculeId);
        var modeles = await requete
            .Select(m => new ModeleResume(m.Id, m.MarqueVehiculeId, m.MarqueVehicule.Nom, m.Nom, m.Moteur, m.Puissance))
            .ToListAsync();
        return modeles
            .OrderBy(m => m.MarqueNom, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(m => m.Nom, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Resultat<int>> EnregistrerModeleAsync(int? id, int marqueVehiculeId, string nom, string? moteur, string? puissance)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat<int>.Echec(Refus);
        if (VerifierNom(nom, "le modèle") is { } erreur) return Resultat<int>.Echec(erreur);

        await using var db = await fabrique.CreateDbContextAsync();
        if (!await db.MarquesVehicules.AnyAsync(m => m.Id == marqueVehiculeId))
            return Resultat<int>.Echec("Choisissez la marque du camion.");
        var n = nom.Trim();
        if (await db.ModelesVehicules.AnyAsync(m => m.MarqueVehiculeId == marqueVehiculeId && m.Nom == n && m.Id != id))
            return Resultat<int>.Echec($"Le modèle « {n} » existe déjà pour cette marque.");

        ModeleVehicule? modele;
        if (id is null)
        {
            modele = new ModeleVehicule();
            db.ModelesVehicules.Add(modele);
        }
        else
        {
            modele = await db.ModelesVehicules.SingleOrDefaultAsync(m => m.Id == id);
            if (modele is null) return Resultat<int>.Echec("Modèle introuvable.");
        }
        modele.MarqueVehiculeId = marqueVehiculeId;
        modele.Nom = n;
        modele.Moteur = Outils.Nettoyer(moteur);
        modele.Puissance = Outils.Nettoyer(puissance);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "ModeleVehicule", modele.Id.ToString(),
            $"{(id is null ? "Création" : "Modification")} : {n}");
        return Resultat<int>.Succes(modele.Id);
    }

    public async Task<Resultat> SupprimerModeleAsync(int id)
    {
        if (!session.Peut(Permissions.ArticlesGerer)) return Resultat.Echec(Refus);

        await using var db = await fabrique.CreateDbContextAsync();
        var modele = await db.ModelesVehicules.SingleOrDefaultAsync(m => m.Id == id);
        if (modele is null) return Resultat.Echec("Modèle introuvable.");
        var nombre = await db.ArticleCompatibilites.CountAsync(c => c.ModeleVehiculeId == id);
        if (nombre > 0) return Resultat.Echec($"{nombre} article(s) sont compatibles avec ce modèle : retirez-le de leurs fiches d'abord.");
        db.ModelesVehicules.Remove(modele);
        await db.SaveChangesAsync();
        await audit.EnregistrerAsync(AuditActions.ReferentielModifie, "ModeleVehicule", id.ToString(), $"Suppression : {modele.Nom}");
        return Resultat.Succes;
    }

    private static string? VerifierNom(string? nom, string quoi)
    {
        if (string.IsNullOrWhiteSpace(nom)) return $"Indiquez le nom de {quoi}.";
        if (nom.Trim().Length > LongueurNom) return $"Le nom de {quoi} est trop long ({LongueurNom} caractères au plus).";
        return null;
    }
}
