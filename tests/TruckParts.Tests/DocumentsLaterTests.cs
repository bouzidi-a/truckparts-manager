using Microsoft.EntityFrameworkCore;
using TruckParts.Domain.Entities;
using TruckParts.Services.Rapports;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class CommandesEtAcomptesTests
{
    private static DocumentSaisie Vente(TypeDocument type, int client, params LigneSaisie[] lignes) =>
        new() { Type = type, ClientId = client, Lignes = [.. lignes] };

    private static async Task<decimal> StockAsync(BaseDeTest t, int article) => (await t.Articles.LireAsync(article))!.StockQte;

    [Fact]
    public async Task Commande_client_acompte_puis_facture_qui_le_deduit()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t, plafond: 100_000);
        // Commande de 5 filtres au garage (900 DA) : 4 500 DA, sans effet sur le stock ni le solde.
        var bcc = await t.Ventes.ValiderAsync(Vente(TypeDocument.CommandeClient, m.Garage, new LigneSaisie(m.Filtre, 5)));
        Assert.True(bcc.Ok, bcc.Erreur);
        var commande = (await t.Ventes.LireAsync(bcc.Valeur))!;
        Assert.Equal("BCC-2026-00001", commande.Numero);
        Assert.Equal(10, await StockAsync(t, m.Filtre));
        Assert.Equal(0, await t.Reglements.SoldeAsync(m.Garage));

        // Acompte de 2 000 DA payé en espèces.
        var fac = await t.Ventes.CreerAcompteAsync(bcc.Valeur, 2_000, [new PaiementSaisie(ModePaiement.Especes, 2_000)]);
        Assert.True(fac.Ok, fac.Erreur);
        var acompte = (await t.Ventes.LireAsync(fac.Valeur))!;
        Assert.Equal("FAC-2026-00001", acompte.Numero);
        Assert.Equal("Acompte sur bon de commande client n° BCC-2026-00001", acompte.Lignes.Single().Designation);
        Assert.Equal(0, acompte.Reste);
        Assert.Equal(0, await t.Reglements.SoldeAsync(m.Garage));
        Assert.Equal(2_000, (await t.Ventes.LireAsync(bcc.Valeur))!.AcomptesVerses);
        Assert.False((await t.Ventes.CreerAcompteAsync(bcc.Valeur, 3_000)).Ok); // dépasserait la commande
        Assert.False((await t.Ventes.AnnulerOffreAsync(bcc.Valeur, "client parti")).Ok); // il faut d'abord rembourser

        // Livraison facturée : la facture déduit l'acompte.
        var saisie = (await t.Ventes.PreparerConversionAsync(bcc.Valeur, TypeDocument.Facture)).Valeur!;
        var fa = await t.Ventes.ValiderAsync(saisie);
        Assert.True(fa.Ok, fa.Erreur);
        var facture = (await t.Ventes.LireAsync(fa.Valeur))!;
        Assert.Equal(2_000, facture.TotalAcomptes);
        Assert.Equal(2_500, facture.NetAPayer);
        Assert.Equal(["FAC-2026-00001"], facture.NumerosAcomptes!.ToArray());
        Assert.Equal(5, await StockAsync(t, m.Filtre));
        Assert.Equal(2_500, await t.Reglements.SoldeAsync(m.Garage));
        // L'acompte n'est déduit qu'une fois.
        var encore = await t.Ventes.ValiderAsync((await t.Ventes.PreparerConversionAsync(bcc.Valeur, TypeDocument.BonLivraison)).Valeur!);
        Assert.True(encore.Ok, encore.Erreur);
        Assert.Equal(0, (await t.Ventes.LireAsync(encore.Valeur))!.TotalAcomptes);

        // Le chiffre d'affaires compte la facture entière (4 500), pas l'acompte en plus.
        var ventes = (await t.Rapports.CalculerAsync(TypeRapport.VentesParClient, new FiltreRapport())).Valeur!;
        Assert.Equal(4_500m + 4_500, ventes.Lignes.Single(l => (string)l[0]! == "Garage Nour")[2]);
    }

    [Fact]
    public async Task Commande_abandonnee_avoir_sur_l_acompte_puis_annulation()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t, plafond: 100_000);
        var devis = await t.Ventes.ValiderAsync(Vente(TypeDocument.Devis, m.Garage, new LigneSaisie(m.Filtre, 2)));
        var conversion = await t.Ventes.PreparerConversionAsync(devis.Valeur, TypeDocument.CommandeClient);
        Assert.True(conversion.Ok, conversion.Erreur);
        var bcc = await t.Ventes.ValiderAsync(conversion.Valeur!);
        Assert.True(bcc.Ok, bcc.Erreur);
        var fac = await t.Ventes.CreerAcompteAsync(bcc.Valeur, 1_000, [new PaiementSaisie(ModePaiement.Especes, 1_000)]);
        Assert.True(fac.Ok, fac.Erreur);

        var ligne = (await t.Ventes.LireAsync(fac.Valeur))!.Lignes.Single();
        var avoir = await t.Ventes.CreerAvoirAsync(fac.Valeur, [new LigneSaisie(null, 1, LigneOrigineId: ligne.Id)], rembourserEspeces: true, "commande abandonnée");
        Assert.True(avoir.Ok, avoir.Erreur);
        Assert.True((await t.Ventes.AnnulerOffreAsync(bcc.Valeur, "client parti")).Ok);
        Assert.Equal(0, await t.Reglements.SoldeAsync(m.Garage));
    }
}

public class FactureRectificativeTests
{
    [Fact]
    public async Task Rectificative_annule_et_remplace_une_facture_non_payee()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t, plafond: 100_000);
        var fa = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Facture, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 3)] });
        Assert.True(fa.Ok, fa.Erreur);
        Assert.Equal(7, (await t.Articles.LireAsync(m.Filtre))!.StockQte);

        // Erreur : le client n'a pris que 2 filtres.
        var saisie = (await t.Ventes.PreparerRectificationAsync(fa.Valeur)).Valeur!;
        saisie.Lignes = [saisie.Lignes[0] with { Quantite = 2 }];
        var rect = await t.Ventes.ValiderAsync(saisie);
        Assert.True(rect.Ok, rect.Erreur);

        var ancienne = (await t.Ventes.LireAsync(fa.Valeur))!;
        var nouvelle = (await t.Ventes.LireAsync(rect.Valeur))!;
        Assert.Equal(StatutDocument.Annule, ancienne.Statut);
        Assert.Contains("remplacée par la facture rectificative FA-2026-00002", ancienne.Note);
        Assert.Equal("FA-2026-00002", nouvelle.Numero);
        Assert.Contains("annule et remplace la facture FA-2026-00001", nouvelle.Note);
        Assert.Equal(8, (await t.Articles.LireAsync(m.Filtre))!.StockQte);
        Assert.Equal(1_800, await t.Reglements.SoldeAsync(m.Garage));
        Assert.False((await t.Ventes.PreparerRectificationAsync(fa.Valeur)).Ok); // déjà annulée
        await using var db = t.Db();
        Assert.Contains(db.JournalAudit, j => j.Action == AuditActions.DocumentAnnule && j.Details!.Contains("FA-2026-00001"));
    }

    [Fact]
    public async Task Facture_payee_ou_de_BL_ne_se_rectifie_pas()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t, plafond: 100_000);
        var payee = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Facture, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 1)] },
            [new PaiementSaisie(ModePaiement.Especes, 500)]);
        Assert.True(payee.Ok, payee.Erreur);
        Assert.Contains("paiement", (await t.Ventes.PreparerRectificationAsync(payee.Valeur)).Erreur);

        var bl = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.BonLivraison, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 1)] });
        var deBl = await t.Ventes.FacturerAsync([bl.Valeur]);
        Assert.Contains("avoir", (await t.Ventes.PreparerRectificationAsync(deBl.Valeur)).Erreur);
        // Même en forçant la saisie, le service refuse.
        var force = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Facture, ClientId = m.Garage, RectifieId = deBl.Valeur, Lignes = [new LigneSaisie(m.Filtre, 1)] });
        Assert.False(force.Ok);
    }

    [Fact]
    public async Task Facture_payee_modifiee_par_avoir_puis_copie()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t, plafond: 100_000);
        var payee = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Facture, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 2, 500, 10)] },
            [new PaiementSaisie(ModePaiement.Especes, 900)]);
        Assert.True(payee.Ok, payee.Erreur);
        var stockAvant = (await t.Articles.LireAsync(m.Filtre))!.StockQte;

        // « Supprimer » / « Modifier » : avoir de toute la facture, pièces remises en stock.
        var detail = (await t.Ventes.LireAsync(payee.Valeur))!;
        var avoir = await t.Ventes.CreerAvoirAsync(payee.Valeur,
            detail.Lignes.Select(l => new LigneSaisie(null, l.Quantite, RetourEnStock: true, LigneOrigineId: l.Id)).ToList(), false, "Annulation");
        Assert.True(avoir.Ok, avoir.Erreur);
        Assert.Equal(stockAvant + 2, (await t.Articles.LireAsync(m.Filtre))!.StockQte);

        // La copie reprend le client, les quantités, les prix et les remises, sans lien avec l'ancienne facture.
        var copie = await t.Ventes.PreparerCopieAsync(payee.Valeur);
        Assert.True(copie.Ok, copie.Erreur);
        Assert.Equal(m.Garage, copie.Valeur!.ClientId);
        Assert.Null(copie.Valeur.RectifieId);
        var ligne = Assert.Single(copie.Valeur.Lignes);
        Assert.Equal((2m, 500m, 10m), (ligne.Quantite, ligne.PrixUnitaire!.Value, ligne.RemisePct!.Value));
        var nouvelle = await t.Ventes.ValiderAsync(copie.Valeur, [new PaiementSaisie(ModePaiement.Especes, 900)]);
        Assert.True(nouvelle.Ok, nouvelle.Erreur);
    }
}
