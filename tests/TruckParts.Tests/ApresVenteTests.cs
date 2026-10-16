using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Impression;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class GarantieTests
{
    [Fact]
    public async Task Certificat_par_piece_vendue_avec_duree_de_la_fiche()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t);
        var demarreur = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "DEM", Designation = "Démarreur 24 V", PrixDetail = 30_000, PrixGarage = 28_000, StockInitial = 3, GarantieMois = 12,
        })).Valeur;
        var fa = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Facture, ClientId = m.Garage, Lignes = [new LigneSaisie(demarreur, 2), new LigneSaisie(m.Filtre, 1)] },
            [new PaiementSaisie(ModePaiement.Especes, 56_900)]);
        Assert.True(fa.Ok, fa.Erreur);
        var lignes = (await t.Ventes.LireAsync(fa.Valeur))!.Lignes;

        var gr = await t.Garanties.CreerAsync(fa.Valeur, lignes[0].Id, "SN-001");
        Assert.True(gr.Ok, gr.Erreur);
        var c = (await t.Garanties.LireAsync(gr.Valeur))!;
        Assert.Equal("GR-2026-00001", c.Numero);
        Assert.Equal(12, c.Mois);
        Assert.Equal(new DateTime(2027, 10, 13), c.DateFinUtc);
        Assert.Contains("défauts de fabrication", c.Conditions);
        Assert.True(c.EnCours(t.Horloge.GetUtcNow().UtcDateTime));

        Assert.False((await t.Garanties.CreerAsync(fa.Valeur, lignes[0].Id, "SN-001")).Ok);             // même numéro de série
        Assert.True((await t.Garanties.CreerAsync(fa.Valeur, lignes[0].Id, "SN-002")).Ok);              // deuxième pièce
        Assert.False((await t.Garanties.CreerAsync(fa.Valeur, lignes[0].Id, "SN-003")).Ok);             // seulement 2 vendues
        Assert.False((await t.Garanties.CreerAsync(fa.Valeur, lignes[1].Id, null)).Ok);                 // le filtre n'a pas de durée
        Assert.True((await t.Garanties.CreerAsync(fa.Valeur, lignes[1].Id, null, mois: 3)).Ok);
        Assert.Single(await t.Garanties.RechercherAsync("SN-002"));
        Assert.Equal(3, (await t.Garanties.RechercherAsync("Garage Nour")).Count);

        var page = MiseEnPage.Composer(ModelesDepart.Creer(TypeModele.CertificatGarantie, ModelesDepart.Classique),
            DonneesImpression.Depuis(c, MiseEnPageTests.Societe())).Single();
        var textes = page.Formes.OfType<FormeTexte>().Select(f => f.Texte).ToList();
        Assert.Contains("CERTIFICAT DE GARANTIE", textes);
        Assert.Contains(textes, x => x.Contains("N° de série : SN-001"));
        Assert.Contains(textes, x => x.Contains("jusqu'au 13/10/2027"));
    }
}

public class RelanceTests
{
    [Fact]
    public async Task Clients_en_retard_et_niveaux_de_relance()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t); // garage : 30 jours de délai de paiement
        var bl = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.BonLivraison, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 2)] });
        Assert.True(bl.Ok, bl.Erreur);
        Assert.Empty(await t.Relances.EchusAsync()); // pas encore échu

        t.Horloge.Avancer(TimeSpan.FromDays(40));
        var echu = Assert.Single(await t.Relances.EchusAsync());
        Assert.Equal(1_800, echu.MontantEchu);
        Assert.Equal(10, echu.JoursRetard);
        Assert.Equal(1, echu.NiveauPropose);

        var lettre = await t.Relances.RelancerAsync(m.Garage, 1);
        Assert.True(lettre.Ok, lettre.Erreur);
        Assert.Contains("1 800,00 DA", lettre.Valeur!.Texte);
        Assert.Contains("01/12/2026", lettre.Valeur.Texte); // 23/11 + 8 jours
        Assert.True((await t.Relances.EchusAsync()).Single().RelanceRecente);
        Assert.Equal(1, (await t.Relances.EchusAsync()).Single().NiveauPropose);

        t.Horloge.Avancer(TimeSpan.FromDays(16));
        Assert.Equal(2, (await t.Relances.EchusAsync()).Single().NiveauPropose);
        Assert.True((await t.Relances.RelancerAsync(m.Garage, 2)).Ok);
        t.Horloge.Avancer(TimeSpan.FromDays(16));
        Assert.Equal(3, (await t.Relances.EchusAsync()).Single().NiveauPropose);
        var demeure = await t.Relances.RelancerAsync(m.Garage, 3);
        Assert.Equal("Mise en demeure de payer", demeure.Valeur!.Objet);
        Assert.Equal(3, (await t.Relances.HistoriqueAsync(m.Garage)).Count);

        var page = MiseEnPage.Composer(ModelesDepart.Creer(TypeModele.LettreRelance, ModelesDepart.Classique),
            DonneesImpression.Depuis(demeure.Valeur, MiseEnPageTests.Societe())).Single();
        var textes = page.Formes.OfType<FormeTexte>().Select(f => f.Texte).ToList();
        Assert.Contains("Objet : Mise en demeure de payer", textes);
        Assert.Contains(textes, x => x.StartsWith("BL-2026-00001"));
        Assert.Contains("1 800,00 DA", textes);

        // Payé : plus rien à relancer.
        Assert.True((await t.Reglements.EncaisserAsync(m.Garage, new PaiementSaisie(ModePaiement.Virement, 1_800))).Ok);
        Assert.Empty(await t.Relances.EchusAsync());
        Assert.False((await t.Relances.RelancerAsync(m.Garage, 1)).Ok);
    }
}
