using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Achats;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class AchatsTests
{
    /// <summary>Un magasin avec deux fournisseurs (local et import) et deux articles, connecté en administrateur.</summary>
    private sealed record Magasin(BaseDeTest T, int Local, int Import, int Filtre, int Kit);

    private static async Task<Magasin> MagasinAsync(BaseDeTest t, decimal soldeInitial = 0)
    {
        await t.ConnecterAdminAsync();
        var local = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "Sétif Pièces Distribution", SoldeInitial = soldeInitial })).Valeur;
        var import = (await t.Fournisseurs.EnregistrerAsync(new FournisseurFiche { Nom = "Trucks Parts Europe", EstImport = true, Devise = "EUR", Pays = "France" })).Valeur;
        // 10 filtres en stock à 600 DA de PMP.
        var filtre = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "F1", Designation = "Filtre à huile", PrixAchatDernier = 600, PrixDetail = 1_000, StockInitial = 10, StockMin = 5, StockMax = 20, PoidsKg = 1,
        })).Valeur;
        var kit = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "EMB", Designation = "Kit d'embrayage", PrixAchatDernier = 40_000, PrixDetail = 72_000, PoidsKg = 19,
        })).Valeur;
        return new Magasin(t, local, import, filtre, kit);
    }

    private static async Task<Article> ArticleAsync(BaseDeTest t, int id)
    {
        await using var db = t.Db();
        return await db.Articles.AsNoTracking().SingleAsync(a => a.Id == id);
    }

    private static async Task<int> ValiderAsync(BaseDeTest t, AchatSaisie saisie)
    {
        var r = await t.Achats.ValiderAsync(saisie);
        Assert.True(r.Ok, r.Erreur);
        return r.Valeur;
    }

    [Fact]
    public async Task Commande_recue_en_deux_fois_puis_soldee()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var commande = await ValiderAsync(t, new AchatSaisie
        {
            Type = TypeAchat.Commande, FournisseurId = m.Local,
            Lignes = [new LigneAchatSaisie(m.Filtre, 20, 550, ReferenceFournisseur: "SPD-F1"), new LigneAchatSaisie(m.Kit, 2, 38_000)],
        });
        var bcf = (await t.Achats.LireAsync(commande))!;
        Assert.Equal("BCF-2026-00001", bcf.Numero);
        Assert.Equal(EtatCommande.EnAttente, bcf.Etat);
        Assert.Equal(10, (await ArticleAsync(t, m.Filtre)).StockQte); // une commande ne touche pas au stock

        // Première livraison : 12 filtres seulement.
        var saisie = (await t.Achats.ReceptionDepuisCommandeAsync(commande)).Valeur!;
        saisie.Lignes = [saisie.Lignes[0] with { Quantite = 12 }];
        var br1 = await ValiderAsync(t, saisie);
        Assert.Equal(EtatCommande.Partielle, (await t.Achats.LireAsync(commande))!.Etat);
        Assert.Equal(22, (await ArticleAsync(t, m.Filtre)).StockQte);

        // On ne reçoit pas plus que ce qui reste attendu.
        var trop = (await t.Achats.ReceptionDepuisCommandeAsync(commande)).Valeur!;
        Assert.Equal([8m, 2m], trop.Lignes.Select(l => l.Quantite).ToArray());
        trop.Lignes = [trop.Lignes[0] with { Quantite = 9 }, trop.Lignes[1]];
        var refus = await t.Achats.ValiderAsync(trop);
        Assert.False(refus.Ok);
        Assert.Contains("8 encore attendus", refus.Erreur);

        // Deuxième livraison : le reste.
        await ValiderAsync(t, (await t.Achats.ReceptionDepuisCommandeAsync(commande)).Valeur!);
        var finale = (await t.Achats.LireAsync(commande))!;
        Assert.Equal(EtatCommande.Recue, finale.Etat);
        Assert.Equal(2, finale.NumerosLies.Count);
        Assert.Equal([20m, 2m], finale.Lignes.Select(l => l.QuantiteRecue).ToArray());
        Assert.False((await t.Achats.ReceptionDepuisCommandeAsync(commande)).Ok);
        Assert.Equal(20, (await t.Achats.LireAsync(br1))!.Lignes.Single().QuantiteCommandee);
    }

    [Fact]
    public async Task Reception_met_a_jour_stock_PMP_dernier_prix_reference_et_emplacement()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var br = await ValiderAsync(t, new AchatSaisie
        {
            Type = TypeAchat.Reception, FournisseurId = m.Local, ReferenceFournisseur = "BL 4512",
            Lignes = [new LigneAchatSaisie(m.Filtre, 10, 800, ReferenceFournisseur: "SPD-F1"), new LigneAchatSaisie(m.Kit, 1, 40_000, 5, Emplacement: "rec")],
        });

        var filtre = await ArticleAsync(t, m.Filtre);
        Assert.Equal(20, filtre.StockQte);
        Assert.Equal(700, filtre.Pmp); // (10 × 600 + 10 × 800) / 20
        Assert.Equal(800, filtre.PrixAchatDernier);
        Assert.Equal(38_000, (await ArticleAsync(t, m.Kit)).Pmp); // remise de 5 %

        await using var db = t.Db();
        var af = await db.ArticleFournisseurs.SingleAsync(a => a.ArticleId == m.Filtre && a.FournisseurId == m.Local);
        Assert.Equal("SPD-F1", af.ReferenceFournisseur);
        Assert.Equal(800, af.DernierPrix);
        Assert.Equal(m.Filtre, await t.Achats.ArticleParReferenceFournisseurAsync(m.Local, "spd f1"));
        var mouvement = await db.MouvementsStock.Where(x => x.ArticleId == m.Filtre).OrderByDescending(x => x.Id).FirstAsync();
        Assert.Equal(TypeMouvement.Achat, mouvement.Type);
        Assert.Equal("BR-2026-00001", mouvement.Document);
        Assert.Equal("REC", (await t.Articles.LireAsync(m.Kit))!.EmplacementPrincipal);

        var detail = (await t.Achats.LireAsync(br))!;
        Assert.Equal(8_000 + 38_000, detail.Montant);
        Assert.Equal(1, detail.SensSolde);
        Assert.Equal(46_000, await t.ReglementsFournisseurs.SoldeAsync(m.Local));

        var inconnu = await t.Achats.ValiderAsync(new AchatSaisie
        {
            Type = TypeAchat.Reception, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Kit, 1, 40_000)],
        });
        Assert.True(inconnu.Ok, "un article qui a déjà un emplacement garde le sien");
        var refus = await t.Achats.ValiderAsync(new AchatSaisie
        {
            Type = TypeAchat.Reception, FournisseurId = m.Local,
            Lignes = [new LigneAchatSaisie((await t.CreerArticleAsync("NEUF", "Pièce neuve")), 1, 100, Emplacement: "Z-99")],
        });
        Assert.False(refus.Ok);
        Assert.Contains("Z-99", refus.Erreur);
    }

    [Fact]
    public async Task Import_en_euros_avec_frais_d_approche_repartis()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var br = await ValiderAsync(t, new AchatSaisie
        {
            Type = TypeAchat.Reception, FournisseurId = m.Import, Devise = "EUR", TauxChange = 150,
            Lignes = [new LigneAchatSaisie(m.Filtre, 100, 4), new LigneAchatSaisie(m.Kit, 4, 200)],
            Frais =
            [
                new FraisSaisie(TypeFrais.Douane, 30_000),                                  // au prorata de la valeur
                new FraisSaisie(TypeFrais.Transport, 17_600, RepartitionFrais.Poids),        // 100 kg + 76 kg
                new FraisSaisie(TypeFrais.Autre, 1_000, Libelle: "Emballage", PayeAuFournisseur: true),
            ],
        });

        var d = (await t.Achats.LireAsync(br))!;
        // Marchandise : 100 × 4 € × 150 = 60 000 DA ; 4 × 200 € × 150 = 120 000 DA.
        Assert.Equal(180_000, d.TotalMarchandise);
        Assert.Equal(48_600, d.TotalFrais);
        Assert.Equal(181_000, d.Montant); // seul l'emballage payé au fournisseur s'ajoute à sa dette
        var filtre = d.Lignes[0];
        var kit = d.Lignes[1];
        Assert.Equal(48_600, filtre.Frais + kit.Frais);
        // Filtre : 1/3 de la douane (10 000) + 100/176 du transport (10 000) + 1/3 de l'emballage (333,33).
        Assert.Equal(20_333.33m, filtre.Frais);
        Assert.Equal(Math.Round((60_000 + 20_333.33m) / 100, 2), filtre.CoutUnitaire);
        Assert.Equal(Math.Round((120_000 + kit.Frais) / 4, 2), kit.CoutUnitaire);
        Assert.Equal(Math.Round((10 * 600 + 100 * filtre.CoutUnitaire) / 110, 2), (await ArticleAsync(t, m.Filtre)).Pmp);
        Assert.Equal(181_000, await t.ReglementsFournisseurs.SoldeAsync(m.Import));
    }

    [Fact]
    public async Task Facture_fournisseur_reprend_les_receptions_sans_doubler_stock_ni_dette()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var br1 = await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Reception, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Filtre, 5, 600)] });
        var br2 = await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Reception, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Kit, 1, 40_000)] });
        Assert.Equal(2, (await t.Achats.ListerAsync(new FiltreAchats(TypeAchat.Reception, m.Local, NonFacturesSeulement: true))).Count);

        var ff = await ValiderAsync(t, new AchatSaisie
        {
            Type = TypeAchat.Facture, FournisseurId = m.Local, ReferenceFournisseur = "F-2026-118", Receptions = [br1, br2], MontantFacture = 43_100,
        });

        var facture = (await t.Achats.LireAsync(ff))!;
        Assert.Equal(43_000, facture.Montant);
        Assert.Equal(100, facture.Ecart);
        Assert.Equal(0, facture.SensSolde);
        Assert.Equal(2, facture.Lignes.Count);
        Assert.Equal(43_000, await t.ReglementsFournisseurs.SoldeAsync(m.Local));
        Assert.Equal(15, (await ArticleAsync(t, m.Filtre)).StockQte);
        Assert.Equal("FF-2026-00001", (await t.Achats.LireAsync(br1))!.FactureNumero);
        Assert.Empty(await t.Achats.ListerAsync(new FiltreAchats(TypeAchat.Reception, m.Local, NonFacturesSeulement: true)));
        Assert.False((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Facture, FournisseurId = m.Local, Receptions = [br1] })).Ok);
        Assert.False((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Facture, FournisseurId = m.Import, Receptions = [br2] })).Ok);

        // Facture directe, sans bon de réception : elle fait l'entrée en stock et la dette.
        await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Facture, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Filtre, 2, 600)] });
        Assert.Equal(17, (await ArticleAsync(t, m.Filtre)).StockQte);
        Assert.Equal(44_200, await t.ReglementsFournisseurs.SoldeAsync(m.Local));
    }

    [Fact]
    public async Task Retour_fournisseur_sort_le_stock_et_reduit_la_dette()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t, soldeInitial: 5_000);
        var retour = await ValiderAsync(t, new AchatSaisie
        {
            Type = TypeAchat.Retour, FournisseurId = m.Local, Motif = "Pièce défectueuse",
            Lignes =
            [
                new LigneAchatSaisie(m.Filtre, 2, 600),
                new LigneAchatSaisie(null, 1, 8_000, Designation: "Ancien embrayage (consigne)", MouvementeStock: false),
            ],
        });

        Assert.Equal(8, (await ArticleAsync(t, m.Filtre)).StockQte);
        var d = (await t.Achats.LireAsync(retour))!;
        Assert.Equal("BRF-2026-00001", d.Numero);
        Assert.Equal(9_200, d.Montant);
        Assert.Equal(5_000 - 9_200, await t.ReglementsFournisseurs.SoldeAsync(m.Local));
        await using (var db = t.Db())
            Assert.Equal(TypeMouvement.RetourFournisseur, (await db.MouvementsStock.OrderByDescending(x => x.Id).FirstAsync()).Type);

        var trop = await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Retour, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Filtre, 50, 600)] });
        Assert.False(trop.Ok);
        Assert.Contains("Stock insuffisant", trop.Erreur);
        Assert.False((await t.Achats.ValiderAsync(new AchatSaisie
        {
            Type = TypeAchat.Commande, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(null, 1, 10, Designation: "Ligne libre")],
        })).Ok);

        // Le fournisseur rembourse le retour.
        Assert.True((await t.Caisse.OuvrirAsync(0)).Ok);
        var remboursement = await t.ReglementsFournisseurs.EncaisserRemboursementAsync(m.Local, new PaiementSaisie(ModePaiement.Especes, 9_200));
        Assert.True(remboursement.Ok, remboursement.Erreur);
        Assert.Equal(5_000, await t.ReglementsFournisseurs.SoldeAsync(m.Local));
        Assert.Empty(await t.ReglementsFournisseurs.RetoursNonRembourses(m.Local));
    }

    [Fact]
    public async Task Paiement_des_plus_anciens_d_abord_et_especes_sorties_de_la_caisse()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Reception, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Filtre, 10, 600)] });
        t.Horloge.Avancer(TimeSpan.FromHours(1));
        var br2 = await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Reception, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Kit, 1, 40_000)] });

        var sansCaisse = await t.ReglementsFournisseurs.PayerAsync(m.Local, new PaiementSaisie(ModePaiement.Especes, 1_000));
        Assert.False(sansCaisse.Ok);
        Assert.False((await t.ReglementsFournisseurs.PayerAsync(m.Local, new PaiementSaisie(ModePaiement.Cheque, 1_000))).Ok);

        Assert.True((await t.Caisse.OuvrirAsync(50_000)).Ok);
        var especes = await t.ReglementsFournisseurs.PayerAsync(m.Local, new PaiementSaisie(ModePaiement.Especes, 8_000));
        Assert.True(especes.Ok, especes.Erreur);
        var cheque = await t.ReglementsFournisseurs.PayerAsync(m.Local,
            new PaiementSaisie(ModePaiement.Cheque, 20_000, "0012345", "BNA", t.Horloge.GetUtcNow().UtcDateTime.AddDays(30)));
        Assert.True(cheque.Ok, cheque.Erreur);

        var ouverts = await t.ReglementsFournisseurs.NonPayesAsync(m.Local);
        Assert.Equal(br2, Assert.Single(ouverts).Id); // le premier BR (6 000) est soldé, le reste va sur le second
        Assert.Equal(40_000 - 22_000, ouverts[0].Reste);
        Assert.Equal(18_000, await t.ReglementsFournisseurs.SoldeAsync(m.Local));
        Assert.Equal(18_000, (await t.Fournisseurs.LireAsync(m.Local))!.Solde);
        Assert.Equal(18_000, (await t.Fournisseurs.RechercherAsync(new FiltreFournisseurs("Sétif"))).Single().Solde);
        Assert.Equal("RF-2026-00002", (await t.ReglementsFournisseurs.ListerAsync(m.Local, null, null)).First().Numero);
        Assert.Single(await t.ReglementsFournisseurs.EcheancierAsync(t.Horloge.GetUtcNow().UtcDateTime));

        var z = await t.Caisse.CloturerAsync(42_000, null);
        Assert.True(z.Ok, z.Erreur);
        Assert.Equal(8_000, z.Valeur!.FournisseursEspeces);
        Assert.Equal(42_000, z.Valeur.Attendu);
        Assert.Equal(0, z.Valeur.Session.Ecart);
    }

    [Fact]
    public async Task Bon_de_sortie_avec_motif_et_droit_valorise_au_PMP()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        Assert.False((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Sortie, Lignes = [new LigneAchatSaisie(m.Filtre, 1)] })).Ok);

        var bs = await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Sortie, Motif = "Casse", Lignes = [new LigneAchatSaisie(m.Filtre, 3)] });
        var usage = await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Sortie, Motif = "Usage interne (camion du magasin)", Lignes = [new LigneAchatSaisie(m.Filtre, 1)] });

        Assert.Equal(6, (await ArticleAsync(t, m.Filtre)).StockQte);
        Assert.Equal(1_800, (await t.Achats.LireAsync(bs))!.Montant);
        await using (var db = t.Db())
        {
            var types = await db.MouvementsStock.Where(x => x.ArticleId == m.Filtre).OrderBy(x => x.Id).Select(x => x.Type).ToListAsync();
            Assert.Equal([TypeMouvement.StockInitial, TypeMouvement.Casse, TypeMouvement.Sortie], types);
            Assert.Contains(db.JournalAudit, j => j.Action == AuditActions.BonSortie);
        }
        Assert.Equal("BS-2026-00002", (await t.Achats.LireAsync(usage))!.Numero);

        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Sortie, Motif = "Perte", Lignes = [new LigneAchatSaisie(m.Filtre, 1)] })).Ok);
    }

    [Fact]
    public async Task Reapprovisionnement_propose_jusqu_au_maximum_moins_ce_qui_est_commande()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        // Le filtre descend à 3 (minimum 5, maximum 20).
        Assert.True((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Sortie, Motif = "Perte", Lignes = [new LigneAchatSaisie(m.Filtre, 7)] })).Ok);
        await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Reception, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Kit, 1, 40_000)] });
        await using (var db = t.Db())
        {
            db.ArticleFournisseurs.Add(new ArticleFournisseur { ArticleId = m.Filtre, FournisseurId = m.Local, DernierPrix = 580, ReferenceFournisseur = "SPD-F1", Prefere = true });
            await db.SaveChangesAsync();
        }

        var suggestion = Assert.Single(await t.Achats.ReapprovisionnementAsync());
        Assert.Equal(m.Filtre, suggestion.ArticleId);
        Assert.Equal(17, suggestion.QuantiteSuggeree);
        Assert.Equal(m.Local, suggestion.FournisseurId);
        Assert.Equal(580, suggestion.DernierPrix);

        var creees = await t.Achats.CreerCommandesAsync([(m.Filtre, m.Local, 17)]);
        Assert.True(creees.Ok, creees.Erreur);
        var brouillon = (await t.Achats.ReprendreAsync(creees.Valeur!.Single()))!;
        Assert.Equal(580, (await t.Achats.LireAsync(creees.Valeur!.Single()))!.Lignes.Single().PrixUnitaire);
        await ValiderAsync(t, brouillon);
        Assert.Empty(await t.Achats.ReapprovisionnementAsync()); // déjà commandé
    }

    [Fact]
    public async Task Cloture_d_une_commande_et_droits()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var commande = await ValiderAsync(t, new AchatSaisie { Type = TypeAchat.Commande, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Filtre, 10, 600)] });
        Assert.True((await t.Achats.CloturerCommandeAsync(commande)).Ok);
        Assert.Equal(StatutAchat.Annule, (await t.Achats.LireAsync(commande))!.Statut);
        Assert.False((await t.Achats.ReceptionDepuisCommandeAsync(commande)).Ok);

        await t.ConnecterAvecRoleAsync(RoleCodes.Magasinier);
        Assert.True((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Reception, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Filtre, 1, 600)] })).Ok);
        Assert.False((await t.ReglementsFournisseurs.PayerAsync(m.Local, new PaiementSaisie(ModePaiement.Virement, 100))).Ok);
        t.RouvrirSession("admin");
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.Achats.ValiderAsync(new AchatSaisie { Type = TypeAchat.Commande, FournisseurId = m.Local, Lignes = [new LigneAchatSaisie(m.Filtre, 1)] })).Ok);
    }

    [Fact]
    public void Repartition_d_un_frais_tombe_juste_au_centime()
    {
        var d = new DocumentAchat { Type = TypeAchat.Reception };
        for (var i = 0; i < 3; i++) d.Lignes.Add(new LigneAchat { Quantite = 1, Total = 100, MouvementeStock = true });
        d.Frais.Add(new FraisApproche { Montant = 100, Repartition = RepartitionFrais.Valeur });
        AchatService.RepartirFrais(d);
        Assert.Equal(100, d.Lignes.Sum(l => l.Frais));
        Assert.All(d.Lignes, l => Assert.InRange(l.Frais, 33.33m, 33.34m));
    }
}
