using Microsoft.EntityFrameworkCore;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Impression;
using TruckParts.Services.Ventes;

namespace TruckParts.Tests;

public class VariablesTests
{
    private static readonly Dictionary<string, string> Valeurs = new()
    {
        ["magasin.nom"] = "Pièces PL Sétif",
        ["magasin.tel"] = "036 11 22 33",
        ["magasin.tel2"] = "",
        ["magasin.email"] = "",
        ["client.nom"] = "Garage Nour",
        ["client.adresse"] = "",
        ["magasin.nif"] = "001919",
        ["magasin.rc"] = "",
    };

    [Fact]
    public void Remplace_les_variables_et_garde_le_texte_fixe()
    {
        Assert.Equal("Facture pour Garage Nour", Variables.Remplacer("Facture pour {client.nom}", Valeurs));
    }

    [Fact]
    public void Un_crochet_ne_s_imprime_que_si_ses_variables_ont_une_valeur()
    {
        Assert.Equal("Tél. 036 11 22 33", Variables.Remplacer("[Tél. {magasin.tel}][ · {magasin.tel2}][ · {magasin.email}]", Valeurs));
        Assert.Equal("NIF 001919", Variables.Remplacer("[RC {magasin.rc}][ · NIF {magasin.nif}]", Valeurs));
    }

    [Fact]
    public void Une_ligne_vide_ou_un_libelle_seul_disparait()
    {
        var texte = "{client.nom}\n{client.adresse}\nTél. : {magasin.tel2}\nFixe";
        Assert.Equal("Garage Nour\nFixe", Variables.Remplacer(texte, Valeurs));
        Assert.Equal("Garage Nour\n\nTél. : \nFixe", Variables.Remplacer(texte, Valeurs, masquerLignesVides: false));
    }

    [Fact]
    public void Une_variable_inconnue_reste_ecrite_pour_que_l_erreur_se_voie()
    {
        Assert.Equal("Client : {client.nomm}", Variables.Remplacer("Client : {client.nomm}", Valeurs));
        Assert.Equal(["client.nom", "page"], Variables.Trouver("{client.nom} — page {page}").ToArray());
    }

    [Fact]
    public void Conditions_simples_inversees_et_combinees()
    {
        var d = new DonneesImpression();
        d.Valeurs["document.chiffre"] = "oui";
        d.Valeurs["lignes.remise"] = "";
        d.Montants["total.remise"] = 0;
        Assert.True(d.Remplit(null));
        Assert.True(d.Remplit("document.chiffre"));
        Assert.False(d.Remplit("lignes.remise"));
        Assert.False(d.Remplit("total.remise"));
        Assert.True(d.Remplit("!lignes.remise"));
        Assert.False(d.Remplit("document.chiffre & lignes.remise"));
        Assert.True(d.Remplit("document.chiffre & !total.remise"));
    }
}

public class MiseEnPageTests
{
    internal static SocieteInfo Societe() => new()
    {
        RaisonSociale = "SARL Pièces Poids Lourds Sétif", Adresse = "Route nationale 5", Ville = "Sétif", Telephone = "036 11 22 33",
        Rc = "19/00-1234567B21", Nif = "001919012345678", Nis = "001919012345678", ArticleImposition = "19012345678", LogoFichier = "logo.png",
    };

    private static IEnumerable<string> Textes(PageComposee page) => page.Formes.OfType<FormeTexte>().Select(t => t.Texte);

    private static bool Contient(PageComposee page, string morceau) => Textes(page).Any(t => t.Contains(morceau, StringComparison.Ordinal));

    [Fact]
    public void Facture_courte_sur_une_page_avec_numero_client_totaux_et_lettres()
    {
        var modele = ModelesDepart.Creer(TypeModele.Facture, ModelesDepart.Classique);
        var pages = MiseEnPage.Composer(modele, DonneesImpression.Exemple(TypeModele.Facture, Societe(), 3));

        var page = Assert.Single(pages);
        Assert.True(Contient(page, "SARL Pièces Poids Lourds Sétif"));
        Assert.True(Contient(page, "N° FA-"));
        Assert.True(Contient(page, "Transports Hamdi SARL"));
        Assert.True(Contient(page, "Kit d'embrayage"));
        Assert.True(Contient(page, "NET À PAYER"));
        Assert.True(Contient(page, "Arrêtée la présente facture à la somme de : "));
        Assert.True(Contient(page, "RC 19/00-1234567B21 · NIF 001919012345678 · NIS 001919012345678 · AI 19012345678"));
        Assert.True(Contient(page, "Page 1 / 1"));
        Assert.Contains(page.Formes, f => f is FormeImage { Fichier: "logo.png" });
        // La consigne du kit d'embrayage a sa petite ligne sous la pièce.
        Assert.True(Contient(page, "Consigne 8 000,00 DA × 1, rendue au retour de l'ancienne pièce"));
        // Remise sur le filtre : colonne affichée.
        Assert.True(Contient(page, "Rem. %"));
    }

    [Fact]
    public void Longue_facture_continue_sur_les_pages_suivantes_et_totaux_en_derniere_page()
    {
        var modele = ModelesDepart.Creer(TypeModele.Facture, ModelesDepart.Classique);
        var donnees = DonneesImpression.Exemple(TypeModele.Facture, Societe(), 60);
        var pages = MiseEnPage.Composer(modele, donnees);

        Assert.True(pages.Count >= 3, $"{pages.Count} pages");
        Assert.All(pages, p => Assert.True(Contient(p, "N° FA-"), "le numéro est rappelé sur chaque page"));
        Assert.True(Contient(pages[0], "Transports Hamdi SARL"));
        Assert.False(Contient(pages[1], "Transports Hamdi SARL"));
        Assert.All(pages.SkipLast(1), p => Assert.False(Contient(p, "NET À PAYER")));
        Assert.True(Contient(pages[^1], "NET À PAYER"));
        Assert.True(Contient(pages[1], $"Page 2 / {pages.Count}"));

        // Chaque ligne du document est imprimée une fois et une seule.
        var designations = pages.SelectMany(Textes).Count(t => t.StartsWith("Kit d'embrayage", StringComparison.Ordinal));
        Assert.Equal(donnees.Lignes.Count(l => l.Champs["designation"].StartsWith("Kit d'embrayage", StringComparison.Ordinal)), designations);
    }

    [Fact]
    public void A_reporter_en_bas_de_page_et_report_en_haut_de_la_suivante()
    {
        var modele = ModelesDepart.Creer(TypeModele.Facture, ModelesDepart.Compact);
        var tableau = modele.Elements.Single(e => e.Type == TypeElement.Tableau);
        tableau.Report = true;
        tableau.MaxLignesParPage = 5;
        var donnees = DonneesImpression.Exemple(TypeModele.Facture, Societe(), 7);
        foreach (var l in donnees.Lignes.ToList())
            donnees.Lignes[donnees.Lignes.IndexOf(l)] = l with { AvecConsigne = false };

        var pages = MiseEnPage.Composer(modele, donnees);

        Assert.Equal(2, pages.Count);
        // Page 1 : 4 lignes + « À reporter » ; page 2 : « Report » + 3 lignes.
        var cumul = donnees.Lignes.Take(4).Sum(l => l.Montant);
        Assert.True(Contient(pages[0], $"À reporter : {FormatImpression.Montant(cumul)} DA"));
        Assert.True(Contient(pages[1], $"Report : {FormatImpression.Montant(cumul)} DA"));
        Assert.False(Contient(pages[1], "À reporter"));
    }

    [Fact]
    public void Bon_de_livraison_non_chiffre_sans_prix_ni_totaux()
    {
        var modele = ModelesDepart.Creer(TypeModele.BonLivraison, ModelesDepart.Classique);
        var donnees = DonneesImpression.Exemple(TypeModele.BonLivraison, Societe(), 3);
        donnees.Valeurs["document.chiffre"] = "";

        var page = Assert.Single(MiseEnPage.Composer(modele, donnees));

        Assert.True(Contient(page, "Empl."));
        Assert.True(Contient(page, "A-03-2-05"));
        Assert.False(Contient(page, "P.U."));
        Assert.False(Contient(page, "72 000,00"));
        Assert.False(Contient(page, "NET À PAYER"));
        Assert.True(Contient(page, "Reçu par (nom, date, signature)"));
    }

    [Fact]
    public void Papier_pre_imprime_n_envoie_pas_l_en_tete_a_l_imprimante()
    {
        var modele = ModelesDepart.Creer(TypeModele.Facture, ModelesDepart.Classique);
        modele.Page.PapierPreImprime = true;
        modele.Page.FondDePage = "papier.png";
        var donnees = DonneesImpression.Exemple(TypeModele.Facture, Societe(), 2);

        var ecran = MiseEnPage.Composer(modele, donnees).Single();
        var imprimante = MiseEnPage.Composer(modele, donnees, new OptionsComposition(PourImprimante: true)).Single();

        Assert.True(Contient(ecran, "SARL Pièces Poids Lourds Sétif"));
        Assert.Equal("papier.png", ecran.FondDePage);
        Assert.False(Contient(imprimante, "SARL Pièces Poids Lourds Sétif"));
        Assert.DoesNotContain(imprimante.Formes, f => f is FormeImage);
        Assert.Null(imprimante.FondDePage);
        Assert.True(Contient(imprimante, "Transports Hamdi SARL"), "les données variables s'impriment toujours");
    }

    [Fact]
    public void Reimpression_avec_filigrane_duplicata_et_element_masque_omis()
    {
        var modele = ModelesDepart.Creer(TypeModele.Proforma, ModelesDepart.Moderne);
        modele.Page.Filigrane = "PROFORMA";
        modele.Elements.Single(e => e.Nom == "Mention proforma").Masque = true;
        var donnees = DonneesImpression.Exemple(TypeModele.Proforma, Societe(), 2);
        donnees.Duplicata = true;

        var page = MiseEnPage.Composer(modele, donnees).Single();

        Assert.Equal(["PROFORMA", "DUPLICATA"], page.Filigranes);
        Assert.False(Contient(page, "Document sans valeur comptable."));
        Assert.True(Contient(MiseEnPage.Composer(modele, donnees, new OptionsComposition(Brouillon: true)).Single(), "Document sans valeur comptable."),
            "l'éditeur montre aussi les éléments masqués");
    }

    [Fact]
    public void Releve_de_compte_avec_solde_d_ouverture_et_anciennete()
    {
        var modele = ModelesDepart.Creer(TypeModele.Releve, ModelesDepart.Classique);
        var page = MiseEnPage.Composer(modele, DonneesImpression.Exemple(TypeModele.Releve, Societe(), 4)).Single();

        Assert.True(Contient(page, "RELEVÉ DE COMPTE"));
        Assert.True(Contient(page, "Solde d'ouverture"));
        Assert.True(Contient(page, "Solde au 30/09/2026"));
        Assert.True(Contient(page, "Ancienneté de ce qui reste dû"));
        Assert.True(Contient(page, "Débit"));
    }

    [Fact]
    public void Bon_de_reception_avec_fournisseur_quantites_et_emplacements()
    {
        var modele = ModelesDepart.Creer(TypeModele.BonReception, ModelesDepart.Classique);
        var page = MiseEnPage.Composer(modele, DonneesImpression.Exemple(TypeModele.BonReception, Societe(), 3)).Single();

        Assert.True(Contient(page, "BON DE RÉCEPTION"));
        Assert.True(Contient(page, "FOURNISSEUR"));
        Assert.True(Contient(page, "Sétif Pièces Distribution"));
        Assert.True(Contient(page, "Réf. fournisseur : BL 4512"));
        Assert.True(Contient(page, "Commande : BCF-2026-00017"));
        Assert.True(Contient(page, "Ranger en"));
        Assert.True(Contient(page, "A-03-2-05"));
        Assert.True(Contient(page, "Frais d'approche"));
        Assert.True(Contient(page, "Réceptionné par"));
        Assert.False(Contient(page, "Arrêté"), "pas de montant en lettres sur un document d'achat");
        Assert.False(Contient(page, "CLIENT"));
    }

    [Fact]
    public void Colonnes_ajustees_a_la_largeur_du_tableau()
    {
        var tableau = new ElementModele
        {
            Type = TypeElement.Tableau, X = 10, Largeur = 100,
            Colonnes = [new() { Champ = "a", Largeur = 30 }, new() { Champ = "b", Largeur = 10, Condition = "x" }, new() { Champ = "c", Largeur = 20 }],
        };
        var colonnes = MiseEnPage.Colonnes(tableau, new DonneesImpression());
        Assert.Equal(["a", "c"], colonnes.Select(c => c.Colonne.Champ).ToArray());
        Assert.Equal(100, colonnes.Sum(c => c.Largeur), 6);
        Assert.Equal(10 + 100.0 * 30 / 50, colonnes[1].X, 6);
    }

    [Theory]
    [InlineData(TypeModele.Facture)]
    [InlineData(TypeModele.BonLivraison)]
    [InlineData(TypeModele.Devis)]
    [InlineData(TypeModele.Proforma)]
    [InlineData(TypeModele.Avoir)]
    [InlineData(TypeModele.Releve)]
    [InlineData(TypeModele.BonCommande)]
    [InlineData(TypeModele.BonReception)]
    [InlineData(TypeModele.RetourFournisseur)]
    [InlineData(TypeModele.BonSortie)]
    [InlineData(TypeModele.CommandeClient)]
    [InlineData(TypeModele.FactureAcompte)]
    [InlineData(TypeModele.CertificatGarantie)]
    [InlineData(TypeModele.LettreRelance)]
    [InlineData(TypeModele.BonTransfert)]
    public void Les_modeles_de_depart_n_ont_aucun_avertissement(TypeModele type)
    {
        foreach (var depart in ModelesDepart.Noms)
            foreach (var position in new[] { "Gauche", "Droite", "Centre" })
            {
                var reglages = new ModelesImpression { PositionLogo = position, MentionFiscale = "Non assujetti à la TVA" };
                var avertissements = VerificationModele.Verifier(ModelesDepart.Creer(type, depart, reglages), type, Societe());
                Assert.True(avertissements.Count == 0, $"{type} {depart} {position} : {string.Join(" | ", avertissements.Select(a => a.Message))}");
            }
    }
}

public class VerificationModeleTests
{
    [Fact]
    public void NIF_masque_ou_supprime_donne_un_avertissement_legal()
    {
        var modele = ModelesDepart.Creer(TypeModele.Facture, ModelesDepart.Classique);
        var identifiants = modele.Elements.Single(e => e.Nom == "Identifiants du magasin");

        identifiants.Masque = true;
        var masque = VerificationModele.Verifier(modele, TypeModele.Facture, MiseEnPageTests.Societe());
        var nif = Assert.Single(masque, a => a.Message.Contains("NIF"));
        Assert.True(nif.Legal);
        Assert.Equal(identifiants.Id, nif.ElementId);

        modele.Elements.Remove(identifiants);
        var supprime = VerificationModele.Verifier(modele, TypeModele.Facture, MiseEnPageTests.Societe());
        Assert.Equal("Le NIF du magasin n'est pas affiché sur la facture.", supprime.Single(a => a.Message.Contains("NIF")).Message);
        Assert.Equal("magasin.nif", supprime.Single(a => a.Message.Contains("NIF")).VariableManquante);
        // Un devis n'a pas les mêmes obligations.
        Assert.DoesNotContain(VerificationModele.Verifier(modele, TypeModele.Devis), a => a.Legal);
    }

    [Fact]
    public void Nom_du_magasin_tape_en_clair_compte_comme_affiche()
    {
        var modele = ModelesDepart.Creer(TypeModele.Facture, ModelesDepart.Classique);
        modele.Elements.Single(e => e.Nom == "Nom du magasin").Texte = "SARL PIÈCES POIDS LOURDS SÉTIF";
        Assert.DoesNotContain(VerificationModele.Verifier(modele, TypeModele.Facture, MiseEnPageTests.Societe()), a => a.Message.Contains("nom du magasin"));
    }

    [Fact]
    public void Erreurs_de_mise_en_page_signalees()
    {
        var modele = ModelesDepart.Creer(TypeModele.Devis, ModelesDepart.Classique);
        modele.Elements.Add(new ElementModele { Type = TypeElement.Texte, Nom = "Slogan", Texte = "Le meilleur prix {client.nomm}", X = 5, Y = 290, Largeur = 50, Hauteur = 5, Taille = 6 });
        modele.Elements.Single(e => e.Type == TypeElement.Tableau).Largeur = 60;

        var messages = VerificationModele.Verifier(modele, TypeModele.Devis).Select(a => a.Message).ToList();

        Assert.Contains(messages, m => m.Contains("« Slogan » sort de la zone imprimable"));
        Assert.Contains(messages, m => m.Contains("très petit (6 pt)"));
        Assert.Contains(messages, m => m.Contains("{client.nomm}"));
        Assert.Contains(messages, m => m.Contains("trop étroit"));
    }

    [Fact]
    public void Logo_de_trop_faible_resolution_signale()
    {
        var modele = ModelesDepart.Creer(TypeModele.Devis, ModelesDepart.Classique);
        var messages = VerificationModele.Verifier(modele, TypeModele.Devis, MiseEnPageTests.Societe(), _ => (80, 60)).Select(a => a.Message);
        Assert.Contains(messages, m => m.Contains("résolution trop faible (80 × 60 pixels)"));
        Assert.Empty(VerificationModele.Verifier(modele, TypeModele.Devis, MiseEnPageTests.Societe(), _ => (600, 400)));
    }
}

public class ModeleServiceTests
{
    [Fact]
    public async Task Premier_usage_cree_un_modele_par_type_d_apres_les_reglages_de_l_etape_4()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        Assert.True((await t.Parametres.EnregistrerAsync(ClesParametres.ModelesImpression,
            new ModelesImpression { Modele = "Moderne", CouleurPrincipale = "#A32D2D", TitreFacture = "FACTURE DE VENTE" })).Ok);

        var modeles = await t.Modeles.ListerAsync();

        Assert.Equal(Enum.GetValues<TypeModele>().Length, modeles.Count);
        Assert.All(modeles, m => Assert.True(m.ParDefaut));
        var facture = modeles.Single(m => m.Type == TypeModele.Facture);
        Assert.Equal("Facture — Moderne", facture.Nom);
        var contenu = (await t.Modeles.LireAsync(facture.Id))!.Contenu;
        Assert.Equal("FACTURE DE VENTE", contenu.Elements.Single(e => e.Nom == "Titre").Texte);
        Assert.Equal("#A32D2D", contenu.Elements.Single(e => e.Nom == "Bandeau").Fond);
        // Une deuxième lecture ne recrée rien.
        Assert.Equal(modeles.Count, (await t.Modeles.ListerAsync()).Count);
    }

    [Fact]
    public async Task Chaque_enregistrement_cree_une_version_et_les_documents_gardent_la_leur()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var facture = (await t.Modeles.ListerAsync(TypeModele.Facture)).Single();
        var v1 = await t.Modeles.PourImpressionAsync(TypeModele.Facture);

        var ouvert = (await t.Modeles.LireAsync(facture.Id))!;
        ouvert.Contenu.Elements.Single(e => e.Nom == "Titre").Texte = "FACTURE N°";
        var r = await t.Modeles.EnregistrerAsync(facture.Id, ouvert.Contenu);
        Assert.True(r.Ok, r.Erreur);
        Assert.Equal(2, r.Valeur);
        // Rien de changé : pas de nouvelle version.
        Assert.Equal(2, (await t.Modeles.EnregistrerAsync(facture.Id, ouvert.Contenu)).Valeur);

        var actuel = await t.Modeles.PourImpressionAsync(TypeModele.Facture);
        Assert.Equal("FACTURE N°", actuel.Contenu.Elements.Single(e => e.Nom == "Titre").Texte);
        var ancien = await t.Modeles.PourImpressionAsync(TypeModele.Facture, v1.VersionId);
        Assert.Equal("FACTURE", ancien.Contenu.Elements.Single(e => e.Nom == "Titre").Texte);
        Assert.Equal(2, (await t.Modeles.HistoriqueAsync(facture.Id)).Count);

        Assert.True((await t.Modeles.RestaurerVersionAsync(facture.Id, 1)).Ok);
        Assert.Equal("FACTURE", (await t.Modeles.PourImpressionAsync(TypeModele.Facture)).Contenu.Elements.Single(e => e.Nom == "Titre").Texte);
        Assert.Equal(3, (await t.Modeles.LireAsync(facture.Id))!.Modele.VersionCourante);

        using var db = t.Db();
        Assert.Contains(db.JournalAudit, j => j.Action == AuditActions.ModeleModifie && j.Details!.Contains("version 2"));
    }

    [Fact]
    public async Task Le_document_imprime_garde_la_version_de_sa_premiere_impression()
    {
        using var t = new BaseDeTest();
        var m = await VenteTests.MagasinAsync(t);
        var r = await t.Ventes.ValiderAsync(new DocumentSaisie { Type = TypeDocument.Facture, ClientId = m.Garage, Lignes = [new LigneSaisie(m.Filtre, 1)] }, []);
        Assert.True(r.Ok, r.Erreur);
        var v1 = await t.Modeles.PourImpressionAsync(TypeModele.Facture);

        await t.Ventes.NoterImpressionAsync(r.Valeur, v1.VersionId);
        var facture = (await t.Modeles.ListerAsync(TypeModele.Facture)).Single();
        var contenu = (await t.Modeles.LireAsync(facture.Id))!.Contenu;
        contenu.Page.Filigrane = "NOUVEAU";
        var v2 = await t.Modeles.EnregistrerAsync(facture.Id, contenu);
        await t.Ventes.NoterImpressionAsync(r.Valeur, (await t.Modeles.PourImpressionAsync(TypeModele.Facture)).VersionId);

        var detail = (await t.Ventes.LireAsync(r.Valeur))!;
        Assert.Equal(v1.VersionId, detail.ModeleVersionId);
        Assert.Equal(2, detail.NombreImpressions);
        Assert.Equal("Garage Nour", DonneesImpression.Depuis(detail, MiseEnPageTests.Societe()).Valeur("client.nom"));
        Assert.True(DonneesImpression.Depuis(detail, MiseEnPageTests.Societe()).Duplicata);
        Assert.Equal("", (await t.Modeles.PourImpressionAsync(TypeModele.Facture, detail.ModeleVersionId)).Contenu.Page.Filigrane);
    }

    [Fact]
    public async Task Creer_dupliquer_renommer_par_defaut_et_supprimer()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var origine = (await t.Modeles.ListerAsync(TypeModele.Facture)).Single();

        var garage = await t.Modeles.CreerAsync("Facture — Garage", TypeModele.Facture, ModelesDepart.Compact);
        Assert.True(garage.Ok, garage.Erreur);
        Assert.False((await t.Modeles.CreerAsync("Facture — Garage", TypeModele.Facture, ModelesDepart.Classique)).Ok);
        var copie = await t.Modeles.DupliquerAsync(garage.Valeur, "Facture — Transporteurs");
        Assert.True(copie.Ok, copie.Erreur);
        Assert.False((await t.Modeles.RenommerAsync(copie.Valeur, "Facture — Garage")).Ok);
        Assert.True((await t.Modeles.RenommerAsync(copie.Valeur, "Facture — Sonatrach")).Ok);

        Assert.True((await t.Modeles.DefinirParDefautAsync(garage.Valeur)).Ok);
        var liste = await t.Modeles.ListerAsync(TypeModele.Facture);
        Assert.Equal(garage.Valeur, liste.Single(x => x.ParDefaut).Id);
        Assert.Equal("Facture — Garage", (await t.Modeles.PourImpressionAsync(TypeModele.Facture)).Nom);

        // Supprimer le modèle par défaut donne ce rôle à un autre ; le dernier ne se supprime pas.
        Assert.True((await t.Modeles.SupprimerAsync(garage.Valeur)).Ok);
        Assert.Single(await t.Modeles.ListerAsync(TypeModele.Facture), x => x.ParDefaut);
        Assert.True((await t.Modeles.SupprimerAsync(copie.Valeur)).Ok);
        var dernier = await t.Modeles.SupprimerAsync(origine.Id);
        Assert.False(dernier.Ok);
        Assert.Contains("seul modèle", dernier.Erreur);
    }

    [Fact]
    public async Task Sans_le_droit_on_ne_modifie_pas_les_modeles()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var facture = (await t.Modeles.ListerAsync(TypeModele.Facture)).Single();
        await t.ConnecterAvecRoleAsync(RoleCodes.Vendeur);

        Assert.False((await t.Modeles.EnregistrerAsync(facture.Id, new ModeleContenu())).Ok);
        Assert.False((await t.Modeles.CreerAsync("X", TypeModele.Facture, ModelesDepart.Classique)).Ok);
        Assert.False((await t.Modeles.DefinirParDefautAsync(facture.Id)).Ok);
        // Le vendeur imprime quand même avec le modèle.
        Assert.NotNull((await t.Modeles.PourImpressionAsync(TypeModele.Facture)).Contenu);
    }

    [Fact]
    public async Task Export_puis_import_avec_les_images()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var source = Path.Combine(t.Dossier, "cachet.png");
        await File.WriteAllBytesAsync(source, [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        var image = t.Modeles.ImporterImage(source);
        Assert.True(image.Ok, image.Erreur);
        Assert.False(t.Modeles.ImporterImage(Path.Combine(t.Dossier, "texte.txt")).Ok);

        var facture = (await t.Modeles.ListerAsync(TypeModele.Facture)).Single();
        var contenu = (await t.Modeles.LireAsync(facture.Id))!.Contenu;
        contenu.Elements.Add(new ElementModele { Type = TypeElement.Image, Nom = "Cachet", Fichier = image.Valeur, X = 20, Y = 258, Largeur = 30, Hauteur = 15 });
        Assert.True((await t.Modeles.EnregistrerAsync(facture.Id, contenu)).Ok);

        var export = await t.Modeles.ExporterAsync(facture.Id);
        Assert.True(export.Ok, export.Erreur);
        // Sur « l'autre poste », l'image n'existe pas encore.
        File.Delete(t.Modeles.CheminImage(image.Valeur!));

        var import = await t.Modeles.ImporterAsync(export.Valeur!);
        Assert.True(import.Ok, import.Erreur);
        var importe = (await t.Modeles.LireAsync(import.Valeur))!;
        Assert.Equal($"{facture.Nom} (2)", importe.Modele.Nom);
        Assert.False(importe.Modele.ParDefaut);
        Assert.Contains(importe.Contenu.Elements, e => e.Nom == "Cachet" && e.Fichier == image.Valeur);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 1, 2, 3], await File.ReadAllBytesAsync(t.Modeles.CheminImage(image.Valeur!)));

        Assert.False((await t.Modeles.ImporterAsync("{\"pas\": \"un modèle\"}")).Ok);
        Assert.False((await t.Modeles.ImporterAsync("pas du json")).Ok);
        using var db = t.Db();
        Assert.Contains(db.JournalAudit, j => j.Action == AuditActions.ModeleImporte);
    }

    [Fact]
    public async Task Le_contenu_survit_a_l_enregistrement_en_json()
    {
        using var t = new BaseDeTest();
        await t.ConnecterAdminAsync();
        var modele = ModelesDepart.Creer(TypeModele.Avoir, ModelesDepart.Moderne);
        var json = ModeleJson.Ecrire(modele);
        Assert.Contains("\"Type\":\"Tableau\"", json);
        Assert.Equal(json, ModeleJson.Ecrire(ModeleJson.Lire(json)));
        await using var db = t.Db();
        Assert.Equal(0, await db.ModelesDocuments.CountAsync());
    }
}
