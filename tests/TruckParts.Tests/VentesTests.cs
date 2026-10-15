using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class MontantEnLettresTests
{
    [Theory]
    [InlineData(0, "zéro dinar algérien")]
    [InlineData(1, "un dinar algérien")]
    [InlineData(21, "vingt et un dinars algériens")]
    [InlineData(71, "soixante et onze dinars algériens")]
    [InlineData(80, "quatre-vingts dinars algériens")]
    [InlineData(81, "quatre-vingt-un dinars algériens")]
    [InlineData(99, "quatre-vingt-dix-neuf dinars algériens")]
    [InlineData(200, "deux cents dinars algériens")]
    [InlineData(201, "deux cent un dinars algériens")]
    [InlineData(1000, "mille dinars algériens")]
    [InlineData(1999, "mille neuf cent quatre-vingt-dix-neuf dinars algériens")]
    [InlineData(80000, "quatre-vingt mille dinars algériens")]
    [InlineData(200000, "deux cent mille dinars algériens")]
    [InlineData(1000000, "un million de dinars algériens")]
    [InlineData(2350000, "deux millions trois cent cinquante mille dinars algériens")]
    [InlineData(25300.5, "vingt-cinq mille trois cents dinars algériens et cinquante centimes")]
    [InlineData(10.01, "dix dinars algériens et un centime")]
    public void Montants_en_toutes_lettres(double montant, string attendu)
    {
        Assert.Equal(attendu, MontantEnLettres.Ecrire((decimal)montant));
    }
}

public class VenteTests
{
    /// <summary>Un magasin prêt à vendre : un article en stock, un client garage à crédit, la caisse ouverte.</summary>
    internal sealed class Magasin
    {
        public required BaseDeTest T { get; init; }
        public int Filtre { get; init; }
        public int Comptoir { get; init; }
        public int Garage { get; init; }
    }

    internal static async Task<Magasin> MagasinAsync(BaseDeTest t, decimal plafond = 10_000)
    {
        await t.ConnecterAdminAsync();
        var filtre = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "F1", Designation = "Filtre à huile", PrixAchatDernier = 600, PrixDetail = 1_000, PrixGarage = 900, StockInitial = 10,
        })).Valeur;
        var comptoir = (await t.Clients.RechercherAsync(new FiltreClients("comptoir"))).Single().Id;
        var garage = (await t.Clients.EnregistrerAsync(new ClientFiche
        {
            Nom = "Garage Nour", Type = TypeClient.Garage, NiveauPrix = NiveauPrix.Garage, PlafondCredit = plafond, DelaiPaiementJours = 30,
            Nif = "001919012345678",
        })).Valeur;
        Assert.True((await t.Caisse.OuvrirAsync(1_000)).Ok);
        return new Magasin { T = t, Filtre = filtre, Comptoir = comptoir, Garage = garage };
    }

    private static DocumentSaisie Vente(TypeDocument type, int client, params LigneSaisie[] lignes) =>
        new() { Type = type, ClientId = client, Lignes = [.. lignes] };

    private static async Task<decimal> StockAsync(BaseDeTest t, int article) => (await t.Articles.LireAsync(article))!.StockQte;

    [Fact]
    public async Task Ticket_paye_en_especes_sort_le_stock_et_ne_laisse_pas_de_dette()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);

        var r = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 2)),
            [new PaiementSaisie(ModePaiement.Especes, 2_000)]);
        Assert.True(r.Ok, r.Erreur);

        var ticket = (await t.Ventes.LireAsync(r.Valeur))!;
        Assert.Equal("TK-2026-00001", ticket.Numero);
        Assert.Equal(2_000, ticket.NetAPayer);
        Assert.Equal(0, ticket.Reste);
        Assert.Equal("Client comptoir", ticket.ClientNom);
        Assert.Equal(8, await StockAsync(t, m.Filtre));
        Assert.Equal(0, await t.Reglements.SoldeAsync(m.Comptoir));
        var mouvement = (await t.Stock.ListerAsync(new(ArticleId: m.Filtre))).First();
        Assert.Equal(TypeMouvement.Vente, mouvement.Type);
        Assert.Equal("TK-2026-00001", mouvement.Document);
    }

    [Fact]
    public async Task Le_niveau_de_prix_et_la_remise_du_client_sont_appliques()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var fiche = (await t.Clients.LireAsync(m.Garage))!;
        fiche.RemisePct = 10;
        await t.Clients.EnregistrerAsync(fiche);

        var proposee = (await t.Ventes.PreparerLigneAsync(m.Filtre, m.Garage))!;
        Assert.Equal(900, proposee.PrixUnitaire);
        Assert.Equal(10, proposee.RemisePct);
        var bl = await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 3)));
        Assert.True(bl.Ok, bl.Erreur);
        var detail = (await t.Ventes.LireAsync(bl.Valeur))!;
        Assert.Equal(2_700, detail.TotalBrut);
        Assert.Equal(270, detail.TotalRemise);
        Assert.Equal(2_430, detail.NetAPayer);
        Assert.Equal(2_430, await t.Reglements.SoldeAsync(m.Garage));
        Assert.Equal(2_430, (await t.Clients.LireAsync(m.Garage))!.Solde);
    }

    [Fact]
    public async Task Paiements_et_caisse_controles()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);

        // Le client comptoir paie tout, tout de suite.
        var credit = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1)));
        Assert.False(credit.Ok);
        Assert.Contains("comptant", credit.Erreur);
        // On n'encaisse pas plus que le net (la monnaie rendue n'est pas un paiement).
        Assert.False((await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1)),
            [new PaiementSaisie(ModePaiement.Especes, 2_000)])).Ok);
        // Chèque sans numéro.
        Assert.False((await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1)),
            [new PaiementSaisie(ModePaiement.Cheque, 1_000)])).Ok);

        // Espèces sans caisse ouverte.
        await t.Caisse.CloturerAsync(1_000, null);
        var sansCaisse = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1)),
            [new PaiementSaisie(ModePaiement.Especes, 1_000)]);
        Assert.False(sansCaisse.Ok);
        Assert.Contains("caisse", sansCaisse.Erreur);

        // Paiement mixte : chèque + carte, sans espèces, donc sans caisse.
        var mixte = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 3)),
            [new PaiementSaisie(ModePaiement.Cheque, 2_000, "0012345", "BNA"), new PaiementSaisie(ModePaiement.Carte, 1_000)]);
        Assert.True(mixte.Ok, mixte.Erreur);
        Assert.Equal(2, (await t.Ventes.LireAsync(mixte.Valeur))!.Paiements.Count);
        Assert.Equal(7, await StockAsync(t, m.Filtre)); // les ventes refusées n'ont rien sorti
    }

    [Fact]
    public async Task Plafond_de_credit_et_client_bloque()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t, plafond: 5_000);
        Assert.True((await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 3)))).Ok); // 2 700

        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        var depasse = await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 3)));
        Assert.False(depasse.Ok);
        Assert.Contains("plafond", depasse.Erreur);
        // Payé en partie, le reste tient dans le plafond.
        await t.Caisse.OuvrirAsync(0);
        Assert.True((await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 3)),
            [new PaiementSaisie(ModePaiement.Especes, 1_000)])).Ok);

        // Le gérant (ici l'administrateur) peut dépasser : c'est écrit au journal.
        t.RouvrirSession("admin");
        Assert.True((await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 3)))).Ok);
        Assert.Contains(await t.Audit.RechercherAsync(), j => j.Action == AuditActions.CreditDepasse);

        // Client bloqué : comptant seulement.
        var fiche = (await t.Clients.LireAsync(m.Garage))!;
        fiche.Bloque = true;
        await t.Clients.EnregistrerAsync(fiche);
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        var bloque = await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 1)));
        Assert.False(bloque.Ok);
        Assert.Contains("bloqué", bloque.Erreur);
    }

    [Fact]
    public async Task Vente_sous_le_cout_et_numerotation_sans_trou()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        await t.Caisse.OuvrirAsync(0);

        var sousCout = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1, PrixUnitaire: 500)),
            [new PaiementSaisie(ModePaiement.Especes, 500)]);
        Assert.False(sousCout.Ok);
        Assert.Contains("prix de revient", sousCout.Erreur);
        var remiseTropForte = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1, RemisePct: 50)),
            [new PaiementSaisie(ModePaiement.Especes, 500)]);
        Assert.False(remiseTropForte.Ok);

        var ok = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1)),
            [new PaiementSaisie(ModePaiement.Especes, 1_000)]);
        Assert.Equal("TK-2026-00001", (await t.Ventes.LireAsync(ok.Valeur))!.Numero); // les refus n'ont pas consommé de numéro
    }

    [Fact]
    public async Task Vente_en_attente_puis_reprise()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var saisie = Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1));
        var attente = await t.Ventes.EnregistrerBrouillonAsync(saisie, enAttente: true);
        Assert.True(attente.Ok, attente.Erreur);
        Assert.Single(await t.Ventes.VentesEnAttenteAsync());
        Assert.Equal(10, await StockAsync(t, m.Filtre)); // en attente : pas de sortie de stock

        var reprise = (await t.Ventes.ReprendreAsync(attente.Valeur))!;
        reprise.Lignes = [new LigneSaisie(m.Filtre, 2)];
        var valide = await t.Ventes.ValiderAsync(reprise, [new PaiementSaisie(ModePaiement.Especes, 2_000)]);
        Assert.True(valide.Ok, valide.Erreur);
        Assert.Equal(attente.Valeur, valide.Valeur); // même document, pas de doublon
        Assert.Empty(await t.Ventes.VentesEnAttenteAsync());
        Assert.Equal(8, await StockAsync(t, m.Filtre));
    }

    [Fact]
    public async Task Devis_converti_en_facture()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var devis = await t.Ventes.ValiderAsync(Vente(TypeDocument.Devis, m.Garage, new LigneSaisie(m.Filtre, 4, PrixUnitaire: 850)));
        Assert.True(devis.Ok, devis.Erreur);
        var detailDevis = (await t.Ventes.LireAsync(devis.Valeur))!;
        Assert.Equal("DV-2026-00001", detailDevis.Numero);
        Assert.Equal(new DateTime(2026, 10, 29), detailDevis.DateValiditeUtc); // 15 jours
        Assert.Equal(10, await StockAsync(t, m.Filtre));
        Assert.Equal(0, await t.Reglements.SoldeAsync(m.Garage));

        var conversion = await t.Ventes.PreparerConversionAsync(devis.Valeur, TypeDocument.Facture);
        Assert.True(conversion.Ok, conversion.Erreur);
        var facture = await t.Ventes.ValiderAsync(conversion.Valeur!);
        Assert.True(facture.Ok, facture.Erreur);
        var detail = (await t.Ventes.LireAsync(facture.Valeur))!;
        Assert.Equal("FA-2026-00001", detail.Numero);
        Assert.Equal("DV-2026-00001", detail.OrigineNumero);
        Assert.Equal(3_400, detail.NetAPayer); // prix du devis gardé
        Assert.Equal("NIF 001919012345678", detail.ClientIdentifiants); // copié du client à la validation
        Assert.Equal(6, await StockAsync(t, m.Filtre));
        Assert.Equal("trois mille quatre cents dinars algériens", detail.MontantEnLettres);
    }

    [Fact]
    public async Task Facture_recapitulative_de_BL_et_facture_sur_ticket()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var bl1 = (await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 1)))).Valeur;
        t.Horloge.Avancer(TimeSpan.FromDays(3));
        var bl2 = (await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 2)))).Valeur;
        Assert.Equal(2, (await t.Ventes.ListerAsync(new(Type: TypeDocument.BonLivraison, ClientId: m.Garage, NonFacturesSeulement: true))).Count);

        var facture = await t.Ventes.FacturerAsync([bl2, bl1]);
        Assert.True(facture.Ok, facture.Erreur);
        var detail = (await t.Ventes.LireAsync(facture.Valeur))!;
        Assert.Equal(2_700, detail.NetAPayer);
        Assert.Equal(0, detail.SensSolde);
        Assert.Equal(["BL-2026-00001", "BL-2026-00002"], detail.NumerosRepris);
        Assert.Contains("BL-2026-00001, BL-2026-00002", detail.Note);
        Assert.Equal(2_700, await t.Reglements.SoldeAsync(m.Garage)); // la facture ne compte pas une 2e fois
        Assert.Equal(7, await StockAsync(t, m.Filtre)); // ni ne ressort le stock
        Assert.Empty(await t.Ventes.ListerAsync(new(Type: TypeDocument.BonLivraison, ClientId: m.Garage, NonFacturesSeulement: true)));
        Assert.False((await t.Ventes.FacturerAsync([bl1])).Ok); // déjà facturé

        var ticket = (await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 1)),
            [new PaiementSaisie(ModePaiement.Especes, 1_000)])).Valeur;
        var surTicket = await t.Ventes.FacturerAsync([ticket]);
        Assert.Contains("ticket n° TK-2026-00001", (await t.Ventes.LireAsync(surTicket.Valeur))!.Note);
    }

    [Fact]
    public async Task Avoir_avec_retour_en_rayon_ou_en_quarantaine()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var facture = (await t.Ventes.ValiderAsync(Vente(TypeDocument.Facture, m.Garage, new LigneSaisie(m.Filtre, 3)))).Valeur; // 2 700
        var ligne = (await t.Ventes.LireAsync(facture))!.Lignes.Single().Id;
        Assert.Equal(7, await StockAsync(t, m.Filtre));

        Assert.False((await t.Ventes.CreerAvoirAsync(facture, [new LigneSaisie(null, 1, LigneOrigineId: ligne)], false, "")).Ok); // motif
        var avoir = await t.Ventes.CreerAvoirAsync(facture, [new LigneSaisie(null, 1, LigneOrigineId: ligne)], false, "erreur de référence");
        Assert.True(avoir.Ok, avoir.Erreur);
        var detail = (await t.Ventes.LireAsync(avoir.Valeur))!;
        Assert.Equal("AV-2026-00001", detail.Numero);
        Assert.Equal(900, detail.NetAPayer);
        Assert.Equal(8, await StockAsync(t, m.Filtre));
        Assert.Equal(1_800, await t.Reglements.SoldeAsync(m.Garage));

        // Pièce défectueuse : avoir, mais pas de retour en rayon.
        Assert.True((await t.Ventes.CreerAvoirAsync(facture, [new LigneSaisie(null, 1, RetourEnStock: false, LigneOrigineId: ligne)], false, "défectueux")).Ok);
        Assert.Equal(8, await StockAsync(t, m.Filtre));
        // Plus que ce qui reste.
        var trop = await t.Ventes.CreerAvoirAsync(facture, [new LigneSaisie(null, 2, LigneOrigineId: ligne)], false, "x");
        Assert.False(trop.Ok);
        Assert.Equal(2, (await t.Ventes.LireAsync(facture))!.Lignes.Single().QuantiteRetournee);

        // Le vendeur ne rembourse pas en espèces.
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);
        Assert.False((await t.Ventes.CreerAvoirAsync(facture, [new LigneSaisie(null, 1, LigneOrigineId: ligne)], true, "x")).Ok);
    }

    [Fact]
    public async Task Consigne_encaissee_puis_rendue_en_especes()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var demarreur = (await t.Articles.EnregistrerAsync(new ArticleFiche
        {
            Code = "DEM", Designation = "Démarreur échange standard", Etat = EtatArticle.EchangeStandard, PrixAchatDernier = 15_000,
            PrixDetail = 20_000, MontantConsigne = 5_000, StockInitial = 2,
        })).Valeur;

        var vente = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(demarreur, 1)),
            [new PaiementSaisie(ModePaiement.Especes, 25_000)]);
        Assert.True(vente.Ok, vente.Erreur);
        Assert.Equal(5_000, (await t.Ventes.LireAsync(vente.Valeur))!.TotalConsigne);
        var consigne = Assert.Single(await t.Ventes.ListerConsignesAsync(m.Comptoir));

        // Ancienne pièce rendue au moment de la vente : pas de consigne.
        var sansConsigne = await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(demarreur, 1, AnciennePieceRendue: true)),
            [new PaiementSaisie(ModePaiement.Especes, 20_000)]);
        Assert.True(sansConsigne.Ok, sansConsigne.Erreur);

        var retour = await t.Ventes.RetournerConsigneAsync(consigne.Id, 5_000, rembourserEspeces: true, "bon état");
        Assert.True(retour.Ok, retour.Erreur);
        Assert.StartsWith("RCS-2026-", (await t.Ventes.LireAsync(retour.Valeur!.Value))!.Numero);
        Assert.Empty(await t.Ventes.ListerConsignesAsync(m.Comptoir));
        Assert.Equal(0, await t.Reglements.SoldeAsync(m.Comptoir));
        Assert.False((await t.Ventes.RetournerConsigneAsync(consigne.Id, 5_000, true, null)).Ok); // une seule fois

        var z = (await t.Caisse.CloturerAsync(41_000, null)).Valeur!;
        Assert.Equal(45_000, z.EspecesEncaissees);
        Assert.Equal(5_000, z.EspecesRemboursees);
        Assert.Equal(41_000, z.Attendu); // fond 1 000 + 45 000 − 5 000
        Assert.Equal(0, z.Session.Ecart);
    }

    [Fact]
    public async Task Reglement_reparti_sur_les_documents_les_plus_anciens_et_releve()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t, plafond: 100_000);
        var bl1 = (await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 2)))).Valeur; // 1 800
        t.Horloge.Avancer(TimeSpan.FromDays(40));
        var bl2 = (await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 3)))).Valeur; // 2 700
        t.Horloge.Avancer(TimeSpan.FromDays(1));

        var r = await t.Reglements.EncaisserAsync(m.Garage, new PaiementSaisie(ModePaiement.Cheque, 2_000, "778899", "CPA", new DateTime(2026, 12, 31)));
        Assert.True(r.Ok, r.Erreur);
        var ouverts = await t.Reglements.DocumentsNonPayesAsync(m.Garage);
        var restant = Assert.Single(ouverts); // le 1er BL est soldé, le 2e payé en partie
        Assert.Equal(bl2, restant.Id);
        Assert.Equal(2_500, restant.Reste);
        Assert.Equal(2_500, await t.Reglements.SoldeAsync(m.Garage));

        var releve = (await t.Reglements.ReleveAsync(m.Garage, null, null))!;
        Assert.Equal(3, releve.Lignes.Count);
        Assert.Equal(2_500, releve.SoldeCloture);
        Assert.Equal(2_500, releve.Du0a30);
        Assert.Contains("chèque n° 778899", releve.Lignes[^1].Libelle);

        // Affectation choisie supérieure au reste : refusée.
        Assert.False((await t.Reglements.EncaisserAsync(m.Garage, new PaiementSaisie(ModePaiement.Virement, 3_000), [(bl2, 3_000)])).Ok);
    }

    [Fact]
    public async Task Cloture_de_caisse_avec_depense_et_ecart()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        await t.Ventes.ValiderAsync(Vente(TypeDocument.Ticket, m.Comptoir, new LigneSaisie(m.Filtre, 2)), [new PaiementSaisie(ModePaiement.Especes, 2_000)]);
        Assert.True((await t.Caisse.SaisirDepenseAsync("Transport", 500, ModePaiement.Especes, "livraison")).Ok);
        Assert.False((await t.Caisse.OuvrirAsync(0)).Ok); // déjà ouverte

        var cloture = await t.Caisse.CloturerAsync(2_400, "billet manquant");
        Assert.True(cloture.Ok, cloture.Erreur);
        var z = cloture.Valeur!;
        Assert.Equal(2_500, z.Attendu); // 1 000 + 2 000 − 500
        Assert.Equal(-100, z.Session.Ecart);
        Assert.Equal("Z-2026-00001", z.Session.NumeroZ);
        Assert.Equal(1, z.NombreVentes);
        Assert.Equal(2_000, z.ChiffreAffaires);
        Assert.Null(await t.Caisse.SessionOuverteAsync());

        // Dépense en espèces sans caisse ouverte : refusée ; par virement : acceptée.
        Assert.False((await t.Caisse.SaisirDepenseAsync("Loyer", 30_000, ModePaiement.Especes, null)).Ok);
        Assert.True((await t.Caisse.SaisirDepenseAsync("Loyer", 30_000, ModePaiement.Virement, null)).Ok);
    }

    [Fact]
    public async Task Un_document_valide_ne_se_supprime_pas_et_un_devis_s_annule()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var bl = (await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 1)))).Valeur;
        Assert.False((await t.Ventes.SupprimerBrouillonAsync(bl)).Ok);
        Assert.False((await t.Ventes.AnnulerOffreAsync(bl, "x")).Ok);

        var devis = (await t.Ventes.ValiderAsync(Vente(TypeDocument.Devis, m.Garage, new LigneSaisie(m.Filtre, 1)))).Valeur;
        Assert.True((await t.Ventes.AnnulerOffreAsync(devis, "client parti ailleurs")).Ok);
        Assert.Equal(StatutDocument.Annule, (await t.Ventes.LireAsync(devis))!.Statut);
        Assert.False((await t.Ventes.PreparerConversionAsync(devis, TypeDocument.Facture)).Ok);
    }

    [Fact]
    public async Task En_tete_de_vente_client_comptoir_camions_et_solde()
    {
        using var t = new BaseDeTest();
        var m = await MagasinAsync(t);
        var premium = (await t.Referentiels.ListerModelesAsync()).Single(x => x.Nom == "Premium").Id;
        var fiche = (await t.Clients.LireAsync(m.Garage))!;
        fiche.Vehicules = [new VehiculeSaisie(premium, "12345 116 19", null, "P-07", 2008, null, null)];
        await t.Clients.EnregistrerAsync(fiche);
        await t.Ventes.ValiderAsync(Vente(TypeDocument.BonLivraison, m.Garage, new LigneSaisie(m.Filtre, 1)));

        Assert.True((await t.Clients.ComptoirAsync()).EstComptoir);
        var camion = Assert.Single(await t.Clients.VehiculesAsync(m.Garage));
        Assert.Equal("Renault Trucks Premium · 12345 116 19 · parc P-07", camion.Libelle);
        Assert.Equal(900, (await t.Clients.ResumeAsync(m.Garage))!.Solde);

        // Le camion choisi est gardé sur le document.
        var bl = await t.Ventes.ValiderAsync(new DocumentSaisie
        {
            Type = TypeDocument.BonLivraison, ClientId = m.Garage, VehiculeClientId = camion.Id, Lignes = [new LigneSaisie(m.Filtre, 1)],
        });
        Assert.Equal("12345 116 19", (await t.Ventes.LireAsync(bl.Valeur))!.Vehicule!.Immatriculation);
        Assert.Contains(await t.Clients.RechercherAsync(new FiltreClients(AvecSoldeSeulement: true)), c => c.Id == m.Garage && c.Solde == 1_800);
    }
}
