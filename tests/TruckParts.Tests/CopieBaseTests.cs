using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain.Entities;
using TruckParts.Services;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class CopieBaseTests
{
    /// <summary>Une base avec des liens dans tous les sens : BL → facture récapitulative (plus récente), garantie, relance, audit.</summary>
    private static async Task<(int Bl, int Facture)> MagasinRempliAsync(BaseDeTest t)
    {
        var m = await VenteTests.MagasinAsync(t);
        var dem = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "DEM", Designation = "Démarreur 24 V", PrixDetail = 30_000, PrixGarage = 28_000, StockInitial = 3, GarantieMois = 12 })).Valeur;
        var bl = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.BonLivraison, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 2), new LigneSaisie(dem, 1)] });
        Assert.True(bl.Ok, bl.Erreur);
        var fa = await t.Ventes.FacturerAsync([bl.Valeur]);
        Assert.True(fa.Ok, fa.Erreur);
        var ligne = (await t.Ventes.LireAsync(bl.Valeur))!.Lignes.Single(l => l.Code == "DEM");
        Assert.True((await t.Garanties.CreerAsync(bl.Valeur, ligne.Id, "SN-1")).Ok);
        t.Horloge.Avancer(TimeSpan.FromDays(40));
        Assert.True((await t.Relances.RelancerAsync(m.Garage, 1)).Ok);
        return (bl.Valeur, fa.Valeur);
    }

    [Fact]
    public async Task Copie_complete_vers_une_base_neuve_avec_les_memes_identifiants()
    {
        using var t = new BaseDeTest();
        var (bl, facture) = await MagasinRempliAsync(t);

        var dossier = Path.Combine(Path.GetTempPath(), "truckparts-tests", "copie-" + Guid.NewGuid().ToString("N"));
        var chemins = new AppPaths(dossier);
        var options = new DbContextOptionsBuilder<TruckPartsDbContext>().UseSqlite(chemins.ChaineConnexion).Options;
        try
        {
            await using (var cible = new TruckPartsDbContext(options))
            {
                DatabaseInitializer.Initialiser(cible); // rôles et dépôt de départ : remplacés par la copie
                await using var source = t.Db();
                var bilan = await CopieBase.CopierAsync(source, cible);
                Assert.True(bilan.Lignes > 50);
                Assert.Equal(await CopieBase.CompterAsync(source), await CopieBase.CompterAsync(cible));
            }

            await using var copie = new TruckPartsDbContext(options);
            var blCopie = await copie.Documents.SingleAsync(d => d.Id == bl);
            Assert.Equal(facture, blCopie.FactureId); // lien vers une ligne copiée après
            var faCopie = await copie.Documents.Include(d => d.Lignes).SingleAsync(d => d.Id == facture);
            await using var origine = t.Db();
            var faOrigine = await origine.Documents.Include(d => d.Lignes).SingleAsync(d => d.Id == facture);
            Assert.Equal(faOrigine.Numero, faCopie.Numero);
            Assert.Equal(faOrigine.NetAPayer, faCopie.NetAPayer);
            Assert.Equal(faOrigine.DateUtc, faCopie.DateUtc);
            Assert.Equal(faOrigine.Type, faCopie.Type);
            Assert.Equal(faOrigine.Lignes.Select(l => (l.Code, l.Quantite, l.PrixUnitaire)), faCopie.Lignes.Select(l => (l.Code, l.Quantite, l.PrixUnitaire)));
            Assert.Equal("SN-1", (await copie.CertificatsGarantie.SingleAsync()).NumeroSerie);

            // La copie continue à vivre : nouveaux identifiants après les anciens, numérotation qui suit.
            copie.Familles.Add(new Famille { Nom = "Nouvelle famille" });
            await copie.SaveChangesAsync();
            Assert.True(await copie.Familles.MaxAsync(f => f.Id) > await origine.Familles.Where(f => f.Nom != "Nouvelle famille").MaxAsync(f => f.Id));
            Assert.Equal(await origine.Compteurs.CountAsync(), await copie.Compteurs.CountAsync());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(dossier, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task Ventes_validees_en_meme_temps_numeros_sans_trou_ni_doublon_et_stock_juste()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t); // 10 filtres en stock, caisse ouverte
        var ventes = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => t.Ventes.ValiderAsync(
            new DocumentSaisie { Type = TypeDocument.Ticket, ClientId = m.Comptoir, Lignes = [new LigneSaisie(m.Filtre, 1)] },
            [new PaiementSaisie(ModePaiement.Especes, 1_000)]))));
        Assert.All(ventes, v => Assert.True(v.Ok, v.Erreur));

        await using var db = t.Db();
        var numeros = await db.Documents.Where(d => d.Type == TypeDocument.Ticket).Select(d => d.Numero!).OrderBy(n => n).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 8).Select(i => $"TK-2026-{i:00000}"), numeros);
        Assert.Equal(2, (await db.Articles.SingleAsync(a => a.Id == m.Filtre)).StockQte);
    }

    [Fact]
    public async Task Une_image_ajoutee_sur_un_poste_arrive_sur_les_autres()
    {
        using var t = new BaseDeTest();
        if (!t.EstPostgres) return; // base locale : un seul PC, rien à partager
        await t.ConnecterAdminAsync();
        var source = Path.Combine(t.Dossier, "logo-source.png");
        await File.WriteAllBytesAsync(source, [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        var nom = t.Parametres.ImporterLogo(source);

        // Deuxième poste : son propre dossier, la même base.
        var autre = new AppPaths(Path.Combine(t.Dossier, "poste2"));
        var images2 = new ImagesService(t.Fabrique_, autre, t.ConfigurationBase);
        Assert.False(File.Exists(images2.Chemin(nom)));
        Assert.Equal(await File.ReadAllBytesAsync(source), await File.ReadAllBytesAsync(images2.Assurer(nom)));

        // Une photo restée seulement sur le poste 2 part au serveur à son démarrage, et revient au poste 1.
        await File.WriteAllBytesAsync(images2.Chemin("article_x.jpg"), [9, 9]);
        Assert.Equal((1, 0), await images2.SynchroniserAsync());
        Assert.Equal((0, 1), await t.Images.SynchroniserAsync());
        Assert.True(t.Images.Existe("article_x.jpg"));
    }

    [Fact]
    public async Task Deux_postes_qui_modifient_le_meme_article_ne_s_ecrasent_pas()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var id = (await t.Articles.EnregistrerAsync(new ArticleFiche { Code = "F1", Designation = "Filtre", StockInitial = 10, PrixDetail = 1_000 })).Valeur;

        await using var poste1 = t.Db();
        await using var poste2 = t.Db();
        var a1 = await poste1.Articles.SingleAsync(a => a.Id == id);
        var a2 = await poste2.Articles.SingleAsync(a => a.Id == id);
        a1.StockQte -= 2;
        await poste1.SaveChangesAsync();
        a2.StockQte -= 3; // calculé sur un stock périmé
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => poste2.SaveChangesAsync());

        await using var verif = t.Db();
        Assert.Equal(8, (await verif.Articles.SingleAsync(a => a.Id == id)).StockQte);
    }
}
