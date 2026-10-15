using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using ZXing;
using ZXing.OneD;

namespace TruckParts.Services.Etiquettes;

public enum Symbologie
{
    Code128,
    Ean13,
}

/// <summary>Code-barres prêt à dessiner : une suite de modules (vrai = barre noire), de gauche à droite.</summary>
public sealed record CodeBarresEncode(string Texte, Symbologie Symbologie, bool[] Modules);

public sealed record EtiquetteArticle(
    string Code, string Designation, string? RefOE, string? Emplacement, decimal PrixDetail, CodeBarresEncode CodeBarres);

public sealed record EtiquetteEmplacement(string Code, string Zone, CodeBarresEncode CodeBarres);

/// <summary>Codes-barres (Code 128, EAN-13) des étiquettes articles et emplacements (docs/09 §8).</summary>
public static class CodesBarres
{
    /// <summary>13 chiffres dont le dernier est la bonne clé de contrôle.</summary>
    public static bool EstEan13(string? texte)
    {
        if (texte is null || texte.Length != 13 || !texte.All(char.IsAsciiDigit)) return false;
        var somme = 0;
        for (var i = 0; i < 12; i++) somme += (texte[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return (10 - somme % 10) % 10 == texte[12] - '0';
    }

    /// <summary>
    /// EAN-13 si le texte en est un valide, sinon Code 128 (lettres sans accents, chiffres, tirets…).
    /// </summary>
    public static CodeBarresEncode Encoder(string texte)
    {
        if (EstEan13(texte)) return new(texte, Symbologie.Ean13, new EAN13Writer().encode(texte));
        var ascii = new string(Normalisation.SansAccents(texte).Where(c => c is >= ' ' and <= '~').ToArray());
        if (ascii.Length == 0) throw new ArgumentException("Texte vide ou sans caractère imprimable.", nameof(texte));
        return new(ascii, Symbologie.Code128, new Code128Writer().encode(ascii));
    }

    /// <summary>Code QR (modules noirs = vrai), sans marge : le dessin ajoute sa zone blanche.</summary>
    public static bool[,] EncoderQr(string texte)
    {
        if (string.IsNullOrEmpty(texte)) throw new ArgumentException("Texte vide.", nameof(texte));
        var matrice = new ZXing.QrCode.QRCodeWriter().encode(texte, BarcodeFormat.QR_CODE, 0, 0,
            new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0, [EncodeHintType.CHARACTER_SET] = "UTF-8" });
        var modules = new bool[matrice.Width, matrice.Height];
        for (var x = 0; x < matrice.Width; x++)
            for (var y = 0; y < matrice.Height; y++)
                modules[x, y] = matrice[x, y];
        return modules;
    }
}

public sealed class EtiquetteService(IDbContextFactory<TruckPartsDbContext> fabrique)
{
    public const int LongueurDesignation = 38;

    /// <summary>
    /// Étiquettes des articles demandés, chacune répétée le nombre de fois voulu.
    /// Code-barres : celui de l'article s'il est un EAN-13 valide, sinon le code du magasin en Code 128.
    /// </summary>
    public async Task<IReadOnlyList<EtiquetteArticle>> ArticlesAsync(IEnumerable<(int ArticleId, int Nombre)> demandes)
    {
        var liste = demandes.Where(d => d.Nombre > 0).ToList();
        var ids = liste.Select(d => d.ArticleId).Distinct().ToList();
        await using var db = await fabrique.CreateDbContextAsync();
        var articles = await db.Articles.AsNoTracking()
            .Where(a => ids.Contains(a.Id))
            .Select(a => new
            {
                a.Id, a.Code, a.Designation, a.CodeBarres, a.PrixDetail,
                RefOE = a.References.Where(r => r.Type == TypeReference.OE).OrderBy(r => r.Id).Select(r => r.Numero).FirstOrDefault(),
                Emplacement = a.Emplacements.Where(e => e.Principal).Select(e => e.Emplacement.Code).FirstOrDefault(),
            })
            .ToDictionaryAsync(a => a.Id);

        var etiquettes = new List<EtiquetteArticle>();
        foreach (var (id, nombre) in liste)
        {
            if (!articles.TryGetValue(id, out var a)) continue;
            var code = CodesBarres.EstEan13(a.CodeBarres) ? CodesBarres.Encoder(a.CodeBarres!) : CodesBarres.Encoder(a.Code);
            var designation = a.Designation.Length <= LongueurDesignation ? a.Designation : a.Designation[..(LongueurDesignation - 1)] + "…";
            var etiquette = new EtiquetteArticle(a.Code, designation, a.RefOE, a.Emplacement, a.PrixDetail, code);
            etiquettes.AddRange(Enumerable.Repeat(etiquette, Math.Min(nombre, 500)));
        }
        return etiquettes;
    }

    /// <summary>Étiquettes de rayon, triées par code (A-01-1-01, A-01-1-02…).</summary>
    public async Task<IReadOnlyList<EtiquetteEmplacement>> EmplacementsAsync(IEnumerable<int> emplacementIds)
    {
        var ids = emplacementIds.Distinct().ToList();
        await using var db = await fabrique.CreateDbContextAsync();
        var emplacements = await db.Emplacements.AsNoTracking()
            .Where(e => ids.Contains(e.Id))
            .OrderBy(e => e.Code)
            .Select(e => new { e.Code, Zone = e.Zone.Nom })
            .ToListAsync();
        return emplacements.Select(e => new EtiquetteEmplacement(e.Code, e.Zone, CodesBarres.Encoder(e.Code))).ToList();
    }
}
