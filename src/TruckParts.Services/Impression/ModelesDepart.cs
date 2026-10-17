using TruckParts.Domain;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;

namespace TruckParts.Services.Impression;

/// <summary>
/// Galerie de départ (docs/11 §6) : Classique (cadres, sobre), Moderne (bandeau de couleur), Compact (plus de lignes par page),
/// pour chaque type de document. Reprend les réglages du premier éditeur (étape 4) : couleur, police, titres, colonnes, textes.
/// </summary>
public static class ModelesDepart
{
    public const string Classique = "Classique";
    public const string Moderne = "Moderne";
    public const string Compact = "Compact";

    /// <summary>Classique en français et en arabe : nom et adresse du magasin en arabe, titres, colonnes et totaux bilingues, montant en lettres arabes.</summary>
    public const string Bilingue = "Bilingue";

    public static IReadOnlyList<string> Noms { get; } = [Classique, Moderne, Compact, Bilingue];

    public static string NomType(TypeModele type) => type switch
    {
        TypeModele.Facture => "Facture",
        TypeModele.BonLivraison => "Bon de livraison",
        TypeModele.Devis => "Devis",
        TypeModele.Proforma => "Proforma",
        TypeModele.Avoir => "Avoir",
        TypeModele.Releve => "Relevé de compte",
        TypeModele.BonCommande => "Bon de commande fournisseur",
        TypeModele.BonReception => "Bon de réception",
        TypeModele.RetourFournisseur => "Retour fournisseur",
        TypeModele.BonSortie => "Bon de sortie",
        TypeModele.CommandeClient => "Bon de commande client",
        TypeModele.FactureAcompte => "Facture d'acompte",
        TypeModele.CertificatGarantie => "Certificat de garantie",
        TypeModele.LettreRelance => "Lettre de relance",
        TypeModele.BonTransfert => "Bon de transfert",
        _ => type.ToString(),
    };

    public static ModeleContenu Creer(TypeModele type, string depart, ModelesImpression? reglages = null)
    {
        var r = reglages ?? new ModelesImpression();
        if (depart == Bilingue) return Bilinguiser(type, Creer(type, Classique, r));
        if (type is TypeModele.CertificatGarantie or TypeModele.LettreRelance) return CreerLettre(type, Noms.Contains(depart) ? depart : Classique, r);
        var style = Noms.Contains(depart) ? depart : Classique;
        var moderne = style == Moderne;
        var compact = style == Compact;
        var accent = string.IsNullOrWhiteSpace(r.CouleurPrincipale) ? "#185FA5" : r.CouleurPrincipale;
        var taille = Math.Clamp(r.TaillePolice, 7, 14) - (compact ? 1 : 0);
        var surBandeau = moderne ? "#FFFFFF" : null;
        var gris = "#5F6670";
        var releve = type == TypeModele.Releve;
        var achat = EstAchat(type);

        var m = new ModeleContenu
        {
            Page = new PageModele { Police = string.IsNullOrWhiteSpace(r.Police) ? "Segoe UI" : r.Police, TaillePolice = taille },
        };
        var e = m.Elements;
        ElementModele Ajouter(ElementModele x)
        {
            e.Add(x);
            return x;
        }

        // ----- En-tête : magasin d'un côté, titre et numéro de l'autre (sur toutes les pages) -----
        var centre = r.PositionLogo == "Centre";
        var droite = r.PositionLogo == "Droite";
        if (moderne)
            Ajouter(new ElementModele { Type = TypeElement.Rectangle, Nom = "Bandeau", X = 10, Y = 10, Largeur = 190, Hauteur = centre ? 38 : 30, Fond = accent, RayonCoins = 2.5, Preimprime = true });

        double xMagasin = droite ? 92 : 10, largeurMagasin = 108, xTitre = droite ? 10 : 120, largeurTitre = 80;
        var alignMagasin = droite ? AlignementTexte.Droite : AlignementTexte.Gauche;
        var alignTitre = droite ? AlignementTexte.Gauche : AlignementTexte.Droite;
        var avecLogo = r.AfficherLogo;
        var marge = moderne ? 3 : 0;

        var coordonnees = (string.IsNullOrWhiteSpace(r.TexteEntete) ? "{magasin.activite}" : r.TexteEntete.Trim()) +
            "\n[{magasin.adresse}][ — {magasin.ville}]\n[Tél. {magasin.tel}][ · {magasin.tel2}][ · {magasin.email}]";
        if (centre)
        {
            if (avecLogo) Ajouter(Logo(94, 11, 22, 14));
            Ajouter(Texte("Nom du magasin", "{magasin.nom}", 10, 26, 190, 8, taille + 6, gras: true, couleur: surBandeau ?? accent, aligne: AlignementTexte.Centre, preimprime: true)).AjusterTaille = true;
            Ajouter(Texte("Coordonnées", coordonnees, 10, 34, 190, 13.5, taille - 1, couleur: surBandeau, aligne: AlignementTexte.Centre, preimprime: true));
            xTitre = 10; largeurTitre = 190;
        }
        else
        {
            var decalLogo = avecLogo ? 34 : 0;
            if (avecLogo) Ajouter(Logo(droite ? 200 - 32 - marge : 10 + marge, 10 + marge * 0.6, 30, moderne ? 24 : 22));
            var largeurTexte = largeurMagasin - decalLogo;
            var xTexte = droite ? xMagasin - marge : xMagasin + decalLogo + marge;
            Ajouter(Texte("Nom du magasin", "{magasin.nom}", xTexte, 11, largeurTexte, 9, taille + 6, gras: true, couleur: surBandeau ?? accent, aligne: alignMagasin, preimprime: true)).AjusterTaille = true;
            Ajouter(Texte("Coordonnées", coordonnees, xTexte, 20, largeurTexte, 17, taille - 1.5, couleur: surBandeau, aligne: alignMagasin, preimprime: true));
        }

        var titre = Titre(type, r);
        if (centre)
        {
            Ajouter(Texte("Titre", titre, 10 + marge, 49, 110, 9, taille + 10, gras: true, couleur: accent)).AjusterTaille = true;
            Ajouter(Texte("Numéro", releve ? "Date : {document.date}" : "N° {document.numero}", 120, 49, 80 - marge, 6, taille + 2, gras: true, aligne: AlignementTexte.Droite));
            Ajouter(Texte("Date", releve ? "Période : {releve.periode}" : DatesTexte(type), 120, 55, 80 - marge, 9, taille - 0.5, aligne: AlignementTexte.Droite));
        }
        else
        {
            var xt = droite ? xTitre + marge : xTitre - marge;
            Ajouter(Texte("Titre", titre, xt, 11, largeurTitre, 11, taille + 12, gras: true, couleur: surBandeau ?? accent, aligne: alignTitre)).AjusterTaille = true;
            Ajouter(Texte("Numéro", releve ? "Date : {document.date}" : "N° {document.numero}", xt, 23, largeurTitre, 6, taille + 2, gras: true, couleur: surBandeau, aligne: alignTitre));
            Ajouter(Texte("Date", releve ? "Période : {releve.periode}" : DatesTexte(type), xt, 29, largeurTitre, 10, taille - 0.5, couleur: surBandeau, aligne: alignTitre));
        }

        var yId = centre ? 64.5 : 42.5;
        Ajouter(Texte("Identifiants du magasin", "[RC {magasin.rc}][ · NIF {magasin.nif}][ · NIS {magasin.nis}][ · AI {magasin.ai}][ · RIB {magasin.rib}][ · Capital {magasin.capital}]",
            10, yId, 190, 4.5, taille - 2, couleur: gris, preimprime: true));
        Ajouter(new ElementModele { Type = TypeElement.Ligne, Nom = "Trait sous l'en-tête", X = 10, Y = yId + 5.5, Largeur = 190, Hauteur = 0, EpaisseurBordure = 0.35, Couleur = accent, Preimprime = true });

        // ----- Client et références (première page) -----
        var yBloc = yId + 8.5;
        var hBloc = compact ? 24 : 30;
        var bordureBloc = moderne ? null : "#B8BEC6";
        var fondBloc = moderne ? "#F3F5F8" : null;
        var largeurClient = releve ? 120 : 108;
        Ajouter(new ElementModele
        {
            Type = TypeElement.Rectangle, Nom = "Cadre client", X = 10, Y = yBloc, Largeur = largeurClient, Hauteur = hBloc, Fond = fondBloc,
            CouleurBordure = bordureBloc, EpaisseurBordure = moderne ? 0 : 0.3, RayonCoins = 1.5, Visibilite = VisibilitePage.PremierePage, Preimprime = !moderne,
        });
        Ajouter(Texte("Titre « Client »", achat ? (type switch { TypeModele.BonSortie => "MOTIF", TypeModele.BonTransfert => "TRANSFERT", _ => "FOURNISSEUR" }) : "CLIENT", 13, yBloc + 1.5, 60, 4.5, taille - 1.5, gras: true, couleur: accent, visibilite: VisibilitePage.PremierePage, preimprime: true));
        Ajouter(Texte("Nom du client", "{client.nom}", 13, yBloc + 6, largeurClient - 6, 6, taille + 2, gras: true, visibilite: VisibilitePage.PremierePage));
        Ajouter(Texte("Coordonnées du client", achat ? "{client.adresse}\n{client.identifiants}" : "{client.adresse}\n{client.identifiants}\n[Camion : {vehicule.modele}][ · {vehicule.immatriculation}][ · VIN {vehicule.vin}]",
            13, yBloc + 12, largeurClient - 6, hBloc - 13, taille - 0.5, visibilite: VisibilitePage.PremierePage));
        if (!releve)
        {
            if (!compact)
                Ajouter(new ElementModele
                {
                    Type = TypeElement.Rectangle, Nom = "Cadre références", X = 122, Y = yBloc, Largeur = 78, Hauteur = hBloc, Fond = fondBloc,
                    CouleurBordure = bordureBloc, EpaisseurBordure = moderne ? 0 : 0.3, RayonCoins = 1.5, Visibilite = VisibilitePage.PremierePage, Preimprime = !moderne,
                });
            Ajouter(Texte("Titre « Références »", "RÉFÉRENCES", 125, yBloc + 1.5, 60, 4.5, taille - 1.5, gras: true, couleur: accent, visibilite: VisibilitePage.PremierePage, preimprime: true));
            Ajouter(Texte("Références", achat
                    ? "[Réf. fournisseur : {document.reference_fournisseur}]\n[Commande : {document.origine}]\n[Réceptions : {document.repris}]\n[Code fournisseur : {client.code}]\nÉtabli par : {vendeur.nom}"
                    : "[Document d'origine : {document.origine}]\n[Documents repris : {document.repris}]\n[Acomptes : {document.acomptes}]\n[Code client : {client.code}]\n[Paiement : {paiement.mode}]\nÉtabli par : {vendeur.nom}",
                125, yBloc + 6.5, 72, hBloc - 7, taille - 1, visibilite: VisibilitePage.PremierePage));
        }

        // ----- Tableau des lignes -----
        var yTableau = yBloc + hBloc + 4;
        var basTableau = 221.0;
        var tableau = Ajouter(new ElementModele
        {
            Type = TypeElement.Tableau, Nom = "Tableau des lignes", X = 10, Y = yTableau, Largeur = 190, Hauteur = basTableau - yTableau,
            YSuite = yBloc, HauteurLigne = compact ? 4.8 : 6, HauteurEntete = compact ? 6 : 7,
            FondEntete = compact ? "#DCDFE3" : accent, CouleurEntete = compact ? "#1C1F24" : "#FFFFFF",
            Bordures = style == Classique ? BorduresTableau.Grille : BorduresTableau.Horizontales,
            FondAlterne = moderne ? "#F1F4F8" : null, Taille = taille - 0.5,
        });
        foreach (var c in releve ? ColonnesReleve() : achat ? ColonnesAchat(type, r) : Colonnes(type, r)) tableau.Colonnes.Add(c);

        // ----- Bas de la dernière page -----
        var avecPrix = "document.chiffre";
        if (releve)
        {
            Ajouter(Texte("Ancienneté", "Ancienneté de ce qui reste dû :\n0 à 30 jours : {releve.du0a30} · 31 à 60 : {releve.du31a60}\n61 à 90 : {releve.du61a90} · plus de 90 jours : {releve.duplus90} DA",
                10, 224, 108, 16, taille - 1, visibilite: VisibilitePage.DernierePage));
            var totalReleve = Ajouter(new ElementModele
            {
                Type = TypeElement.Totaux, Nom = "Solde", X = 105, Y = 224, Largeur = 95, Hauteur = 12, Visibilite = VisibilitePage.DernierePage,
                CouleurBordure = accent, Taille = taille,
            });
            totalReleve.LignesTotaux.Add(new LigneTotal { Champ = "releve.solde", Libelle = "Solde au {releve.au}", Fort = true });
        }
        else
        {
            if (r.MontantEnLettres && !achat)
                Ajouter(Texte("Montant en lettres", $"{PhraseLettres(type)} : {{total.lettres}}.", 10, 224, 108, 13, taille - 0.5, gras: true,
                    visibilite: VisibilitePage.DernierePage, condition: avecPrix));
            var totaux = Ajouter(new ElementModele
            {
                Type = TypeElement.Totaux, Nom = "Totaux", X = 122, Y = 224, Largeur = 78, Hauteur = 30, Visibilite = VisibilitePage.DernierePage,
                Condition = avecPrix, CouleurBordure = accent, Taille = taille,
            });
            foreach (var l in achat ? LignesTotauxAchat(type) : LignesTotaux(type)) totaux.LignesTotaux.Add(l);

            var y = 238.0;
            if (type == TypeModele.Proforma)
            {
                Ajouter(Texte("Mention proforma", "Document sans valeur comptable.", 10, y, 108, 5, taille, gras: true, visibilite: VisibilitePage.DernierePage));
                y += 5;
            }
            if (!string.IsNullOrWhiteSpace(r.MentionFiscale) && !achat)
            {
                Ajouter(Texte("Mention fiscale", r.MentionFiscale.Trim(), 10, y, 108, 5, taille - 0.5, gras: true, visibilite: VisibilitePage.DernierePage));
                y += 5;
            }
            Ajouter(Texte("Note du document", "{document.note}", 10, y, 108, 253 - y, taille - 1, visibilite: VisibilitePage.DernierePage));

            if (achat && SignaturesAchat(type) is var (signatureMagasin, signatureTiers) && signatureMagasin is not null)
            {
                Ajouter(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre signature magasin", X = 10, Y = 256, Largeur = 92, Hauteur = 19, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5, Visibilite = VisibilitePage.DernierePage });
                Ajouter(Texte("Signature magasin", signatureMagasin, 13, 257, 86, 5, taille - 1.5, couleur: gris, visibilite: VisibilitePage.DernierePage));
                Ajouter(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre signature fournisseur", X = 108, Y = 256, Largeur = 92, Hauteur = 19, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5, Visibilite = VisibilitePage.DernierePage });
                Ajouter(Texte("Signature fournisseur", signatureTiers!, 111, 257, 86, 5, taille - 1.5, couleur: gris, visibilite: VisibilitePage.DernierePage));
            }
            if (r.CadreSignature && type is TypeModele.Facture or TypeModele.BonLivraison)
            {
                Ajouter(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre signature magasin", X = 10, Y = 256, Largeur = 92, Hauteur = 19, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5, Visibilite = VisibilitePage.DernierePage });
                Ajouter(Texte("Signature magasin", "Le magasin (cachet et signature)", 13, 257, 86, 5, taille - 1.5, couleur: gris, visibilite: VisibilitePage.DernierePage));
                Ajouter(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre signature client", X = 108, Y = 256, Largeur = 92, Hauteur = 19, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5, Visibilite = VisibilitePage.DernierePage });
                Ajouter(Texte("Signature client", type == TypeModele.BonLivraison ? "Reçu par (nom, date, signature)" : "Le client", 111, 257, 86, 5, taille - 1.5, couleur: gris, visibilite: VisibilitePage.DernierePage));
            }
        }

        if (!string.IsNullOrWhiteSpace(r.TexteConditions) && !achat)
            Ajouter(Texte("Conditions de vente", r.TexteConditions.Trim(), 10, 276.5, 190, 5.5, taille - 2.5, couleur: gris, visibilite: VisibilitePage.DernierePage));
        if (!string.IsNullOrWhiteSpace(r.TextePied) && !achat)
            Ajouter(Texte("Phrase de fin", r.TextePied.Trim(), 40, 282.5, 130, 4.5, taille - 1, couleur: accent, aligne: AlignementTexte.Centre, visibilite: VisibilitePage.DernierePage));
        Ajouter(Texte("Numéro de page", "Page {page} / {pages}", 165, 282.5, 35, 4.5, taille - 2, couleur: gris, aligne: AlignementTexte.Droite));
        return m;
    }

    /// <summary>
    /// Certificat de garantie et lettre de relance : pas de tableau de vente, une mise en page de lettre
    /// (en-tête du magasin, destinataire, texte, signature).
    /// </summary>
    private static ModeleContenu CreerLettre(TypeModele type, string depart, ModelesImpression r)
    {
        var moderne = depart == Moderne;
        var accent = string.IsNullOrWhiteSpace(r.CouleurPrincipale) ? "#185FA5" : r.CouleurPrincipale;
        var taille = Math.Clamp(r.TaillePolice, 7, 14);
        var gris = "#5F6670";
        var m = new ModeleContenu { Page = new PageModele { Police = string.IsNullOrWhiteSpace(r.Police) ? "Segoe UI" : r.Police, TaillePolice = taille } };
        var e = m.Elements;
        var surBandeau = moderne ? "#FFFFFF" : null;
        if (moderne)
            e.Add(new ElementModele { Type = TypeElement.Rectangle, Nom = "Bandeau", X = 10, Y = 10, Largeur = 190, Hauteur = 30, Fond = accent, RayonCoins = 2.5, Preimprime = true });
        var decalLogo = r.AfficherLogo ? 34 : 0;
        var marge = moderne ? 3 : 0;
        if (r.AfficherLogo) e.Add(Logo(10 + marge, 10 + marge * 0.6, 30, moderne ? 24 : 22));
        var nom = Texte("Nom du magasin", "{magasin.nom}", 10 + decalLogo + marge, 11, 108 - decalLogo, 9, taille + 6, gras: true, couleur: surBandeau ?? accent, preimprime: true);
        nom.AjusterTaille = true;
        e.Add(nom);
        e.Add(Texte("Coordonnées", "[{magasin.adresse}][ — {magasin.ville}]\n[Tél. {magasin.tel}][ · {magasin.tel2}][ · {magasin.email}]",
            10 + decalLogo + marge, 20, 108 - decalLogo, 12, taille - 1.5, couleur: surBandeau, preimprime: true));
        var garantie = type == TypeModele.CertificatGarantie;
        var titre = Texte("Titre", garantie ? "CERTIFICAT DE GARANTIE" : "{relance.objet}", 120 - marge, 11, 80, 11, garantie ? taille + 9 : taille + 5, gras: true,
            couleur: surBandeau ?? accent, aligne: AlignementTexte.Droite);
        titre.AjusterTaille = true;
        e.Add(titre);
        e.Add(Texte("Numéro", garantie ? "N° {document.numero}" : "[{magasin.ville}, le ]{document.date}", 120 - marge, 24, 80, 6, taille + 1, gras: garantie,
            couleur: surBandeau, aligne: AlignementTexte.Droite));
        if (garantie) e.Add(Texte("Date", "Date : {document.date}", 120 - marge, 30, 80, 6, taille - 0.5, couleur: surBandeau, aligne: AlignementTexte.Droite));
        e.Add(Texte("Identifiants du magasin", "[RC {magasin.rc}][ · NIF {magasin.nif}][ · NIS {magasin.nis}][ · AI {magasin.ai}][ · RIB {magasin.rib}]",
            10, 42.5, 190, 4.5, taille - 2, couleur: gris, preimprime: true));
        e.Add(new ElementModele { Type = TypeElement.Ligne, Nom = "Trait sous l'en-tête", X = 10, Y = 48, Largeur = 190, Hauteur = 0, EpaisseurBordure = 0.35, Couleur = accent, Preimprime = true });

        if (garantie)
        {
            e.Add(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre client", X = 10, Y = 54, Largeur = 92, Hauteur = 28, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5 });
            e.Add(Texte("Titre « Client »", "CLIENT", 13, 55.5, 60, 4.5, taille - 1.5, gras: true, couleur: accent));
            e.Add(Texte("Client", "{client.nom}\n{client.adresse}", 13, 61, 86, 20, taille + 0.5));
            e.Add(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre achat", X = 108, Y = 54, Largeur = 92, Hauteur = 28, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5 });
            e.Add(Texte("Titre « Achat »", "ACHAT", 111, 55.5, 60, 4.5, taille - 1.5, gras: true, couleur: accent));
            e.Add(Texte("Achat", "Acheté le {garantie.debut}\nDocument : {garantie.document}\nVendeur : {vendeur.nom}", 111, 61, 86, 20, taille));
            e.Add(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre pièce", X = 10, Y = 88, Largeur = 190, Hauteur = 52, Fond = "#F3F5F8", RayonCoins = 2 });
            e.Add(Texte("Titre « Pièce garantie »", "PIÈCE GARANTIE", 14, 91, 100, 5, taille - 1, gras: true, couleur: accent));
            e.Add(Texte("Pièce", "{garantie.designation}", 14, 98, 182, 8, taille + 4, gras: true));
            e.Add(Texte("Détail de la pièce", "Code : {garantie.code}[\nRéférence : {garantie.reference}][\nN° de série : {garantie.serie}]", 14, 107, 110, 22, taille + 1));
            e.Add(Texte("Durée", "Garantie {garantie.mois} mois\njusqu'au {garantie.fin}", 126, 107, 70, 22, taille + 3, gras: true, couleur: accent, aligne: AlignementTexte.Droite));
            e.Add(Texte("Titre « Conditions »", "CONDITIONS DE LA GARANTIE", 10, 148, 120, 5, taille - 1, gras: true, couleur: accent));
            e.Add(Texte("Conditions", "{garantie.conditions}", 10, 154, 190, 60, taille - 0.5));
            e.Add(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre signature magasin", X = 10, Y = 225, Largeur = 92, Hauteur = 28, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5 });
            e.Add(Texte("Signature magasin", "Le magasin (cachet et signature)", 13, 226, 86, 5, taille - 1.5, couleur: gris));
            e.Add(new ElementModele { Type = TypeElement.Rectangle, Nom = "Cadre signature client", X = 108, Y = 225, Largeur = 92, Hauteur = 28, CouleurBordure = "#B8BEC6", EpaisseurBordure = 0.3, RayonCoins = 1.5 });
            e.Add(Texte("Signature client", "Le client", 111, 226, 86, 5, taille - 1.5, couleur: gris));
            e.Add(Texte("Rappel", "Conservez ce certificat avec votre document de vente : il est demandé pour toute réclamation.", 10, 262, 190, 6, taille - 1.5,
                couleur: gris, aligne: AlignementTexte.Centre));
        }
        else
        {
            e.Add(Texte("Destinataire", "{client.nom}\n{client.adresse}\n{client.identifiants}", 115, 58, 85, 24, taille + 0.5));
            e.Add(Texte("Objet", "Objet : {relance.objet}", 10, 88, 190, 6, taille + 1, gras: true));
            e.Add(Texte("Texte de la lettre", "{relance.texte}", 10, 98, 190, 62, taille + 0.5));
            var tableau = new ElementModele
            {
                Type = TypeElement.Tableau, Nom = "Documents échus", X = 10, Y = 164, Largeur = 190, Hauteur = 66, YSuite = 54, HauteurLigne = 5.5, HauteurEntete = 6.5,
                FondEntete = moderne ? accent : "#DCDFE3", CouleurEntete = moderne ? "#FFFFFF" : "#1C1F24", Bordures = BorduresTableau.Horizontales, Taille = taille - 0.5,
            };
            foreach (var c in new ColonneTableau[]
            {
                new() { Champ = "piece", Titre = "Document", Largeur = 34 }, new() { Champ = "date", Titre = "Date", Largeur = 24 },
                new() { Champ = "echeance", Titre = "Échéance", Largeur = 24 }, new() { Champ = "retard", Titre = "Retard (jours)", Largeur = 26, Alignement = AlignementTexte.Droite },
                new() { Champ = "montant", Titre = "Montant", Largeur = 30, Alignement = AlignementTexte.Droite }, new() { Champ = "reste", Titre = "Reste dû", Largeur = 30, Alignement = AlignementTexte.Droite },
            })
                tableau.Colonnes.Add(c);
            e.Add(tableau);
            var totaux = new ElementModele
            {
                Type = TypeElement.Totaux, Nom = "Total dû", X = 105, Y = 233, Largeur = 95, Hauteur = 10, Visibilite = VisibilitePage.DernierePage, CouleurBordure = accent, Taille = taille,
            };
            totaux.LignesTotaux.Add(new LigneTotal { Champ = "total.net", Libelle = "TOTAL DÛ", Fort = true });
            e.Add(totaux);
            e.Add(Texte("Signature", "Le gérant\n\n\n(cachet et signature)", 120, 250, 80, 24, taille, aligne: AlignementTexte.Centre, visibilite: VisibilitePage.DernierePage));
        }
        e.Add(Texte("Numéro de page", "Page {page} / {pages}", 165, 282.5, 35, 4.5, taille - 2, couleur: gris, aligne: AlignementTexte.Droite));
        return m;
    }

    // ---------- Morceaux ----------

    private static ElementModele Logo(double x, double y, double l, double h) => new()
    {
        Type = TypeElement.Image, Nom = "Logo", X = x, Y = y, Largeur = l, Hauteur = h, Fichier = "{magasin.logo}", Condition = "magasin.logo", Preimprime = true,
    };

    /// <summary>
    /// Le modèle Classique rendu bilingue (usage commercial algérien) : bandeau arabe du magasin sous l'en-tête, titre
    /// « FACTURE — فاتورة », colonnes sur deux lignes, totaux, blocs et signatures en deux langues, montant en lettres arabes.
    /// </summary>
    private static ModeleContenu Bilinguiser(TypeModele type, ModeleContenu m)
    {
        var e = m.Elements;
        ElementModele? Trouver(string nom) => e.FirstOrDefault(x => x.Nom == nom);
        var titre = Trouver("Titre");
        if (titre is not null) titre.Texte = $"{titre.Texte} — {{document.titre_ar}}";
        foreach (var (nom, arabe) in new[] { ("Titre « Client »", Arabe.Client), ("Titre « Références »", Arabe.References) })
            if (Trouver(nom) is { } t) t.Texte = $"{t.Texte} — {(nom.Contains("Client") && t.Texte == "FOURNISSEUR" ? Arabe.Fournisseur : arabe)}";

        var trait = Trouver("Trait sous l'en-tête");
        var tableau = e.FirstOrDefault(x => x.Type == TypeElement.Tableau);
        var taille = m.Page.TaillePolice;
        if (trait is not null && tableau is not null && type != TypeModele.CertificatGarantie && type != TypeModele.LettreRelance)
        {
            // Bandeau arabe du magasin (droite à gauche) sous le trait de l'en-tête ; le reste de la page descend d'autant.
            const double decalage = 8;
            var haut = trait.Y + 0.5;
            foreach (var x in e.Where(x => x.Y > trait.Y + 0.1 && x.Y < 221))
            {
                x.Y += decalage;
                if (x == tableau) x.Hauteur -= decalage;
            }
            if (tableau.YSuite is { } suite) tableau.YSuite = suite + decalage;
            e.Add(new ElementModele
            {
                Type = TypeElement.Texte, Nom = "Magasin (arabe)", Texte = "{magasin.nom_ar}[ — {magasin.activite_ar}][ — {magasin.adresse_ar}]",
                X = 10, Y = haut + 0.5, Largeur = 190, Hauteur = decalage - 1.5, Taille = Math.Max(taille, 7), Gras = true,
                Alignement = AlignementTexte.Droite, DroiteAGauche = true, AjusterTaille = true, Preimprime = true,
            });
        }

        if (tableau is not null)
        {
            tableau.HauteurEntete = Math.Max(tableau.HauteurEntete, 10);
            foreach (var c in tableau.Colonnes)
            {
                var arabe = c.Champ switch
                {
                    "code" => Arabe.Code, "designation" => Arabe.Designation, "reference" => Arabe.Reference, "quantite" => Arabe.Quantite,
                    "prix" => Arabe.Prix, "remise" => Arabe.Remise, "montant" => Arabe.Montant, "emplacement" => Arabe.Emplacement,
                    "date" => Arabe.Date, _ => null,
                };
                if (arabe is not null) c.Titre = $"{c.Titre}\n{arabe}";
            }
        }

        if (e.FirstOrDefault(x => x.Type == TypeElement.Totaux) is { } totaux)
        {
            totaux.X -= 18;
            totaux.Largeur += 18;
            foreach (var l in totaux.LignesTotaux)
            {
                var arabe = l.Champ switch
                {
                    "total.brut" => Arabe.Total, "total.remise" => Arabe.Remise, "total.consigne" => Arabe.Consigne, "total.acompte" => Arabe.Acomptes,
                    "total.net" => Arabe.NetAPayer, "total.paye" => Arabe.DejaPaye, "total.reste" => Arabe.Reste, _ => null,
                };
                if (arabe is not null) l.Libelle = $"{l.Libelle} — {arabe}";
            }
        }

        if (Trouver("Montant en lettres") is { } lettres)
        {
            lettres.Largeur = 88;
            lettres.Hauteur = 11;
            var arabe = new ElementModele
            {
                Type = TypeElement.Texte, Nom = "Montant en lettres (arabe)", Texte = "{phrase.lettres_ar}: {total.lettres_ar}.",
                X = lettres.X, Y = lettres.Y + lettres.Hauteur, Largeur = 88, Hauteur = 10, Taille = lettres.Taille, Gras = true,
                Alignement = AlignementTexte.Droite, DroiteAGauche = true, Visibilite = VisibilitePage.DernierePage, Condition = lettres.Condition,
            };
            e.Add(arabe);
            // Les mentions et la note descendent sous le montant arabe.
            foreach (var x in e.Where(x => x.Nom is "Mention proforma" or "Mention fiscale" or "Note du document"))
            {
                x.Y += 9;
                if (x.Nom == "Note du document") x.Hauteur = Math.Max(253 - x.Y, 5);
            }
        }

        foreach (var (nom, arabe) in new[] { ("Signature magasin", Arabe.SignatureMagasin), ("Signature client", Arabe.SignatureClient), ("Signature fournisseur", Arabe.RecuPar) })
            if (Trouver(nom) is { } s) s.Texte = $"{s.Texte} — {arabe}";
        return m;
    }

    private static ElementModele Texte(string nom, string texte, double x, double y, double l, double h, double taille, bool gras = false,
        string? couleur = null, AlignementTexte aligne = AlignementTexte.Gauche, VisibilitePage visibilite = VisibilitePage.ToutesLesPages,
        bool preimprime = false, string? condition = null) => new()
    {
        Type = TypeElement.Texte, Nom = nom, Texte = texte, X = x, Y = y, Largeur = l, Hauteur = h, Taille = Math.Max(taille, 7), Gras = gras,
        Couleur = couleur, Alignement = aligne, Visibilite = visibilite, Preimprime = preimprime, Condition = condition,
    };

    private static string Titre(TypeModele type, ModelesImpression r) => type switch
    {
        TypeModele.Facture => r.TitreFacture,
        TypeModele.BonLivraison => r.TitreBonLivraison,
        TypeModele.Devis => r.TitreDevis,
        TypeModele.Proforma => r.TitreProforma,
        TypeModele.Avoir => r.TitreAvoir,
        TypeModele.BonCommande => "BON DE COMMANDE",
        TypeModele.BonReception => "BON DE RÉCEPTION",
        TypeModele.RetourFournisseur => "BON DE RETOUR",
        TypeModele.BonSortie => "BON DE SORTIE",
        TypeModele.CommandeClient => "BON DE COMMANDE",
        TypeModele.FactureAcompte => "FACTURE D'ACOMPTE",
        TypeModele.BonTransfert => "BON DE TRANSFERT",
        _ => "RELEVÉ DE COMPTE",
    };

    private static string DatesTexte(TypeModele type) => type switch
    {
        TypeModele.Devis or TypeModele.Proforma => "Date : {document.date}[\nValable jusqu'au : {document.validite}]",
        TypeModele.CommandeClient => "Date : {document.date}",
        TypeModele.BonCommande => "Date : {document.date}[\nLivraison prévue : {document.validite}]",
        TypeModele.BonReception or TypeModele.RetourFournisseur or TypeModele.BonSortie or TypeModele.BonTransfert => "Date : {document.date}",
        _ => "Date : {document.date}[\nÉchéance : {document.echeance}]",
    };

    private static string PhraseLettres(TypeModele type) => type switch
    {
        TypeModele.Facture => "Arrêtée la présente facture à la somme de",
        TypeModele.Proforma => "Arrêtée la présente facture proforma à la somme de",
        TypeModele.FactureAcompte => "Arrêtée la présente facture d'acompte à la somme de",
        TypeModele.CommandeClient => "Arrêté le présent bon de commande à la somme de",
        TypeModele.Avoir => "Arrêté le présent avoir à la somme de",
        TypeModele.Devis => "Arrêté le présent devis à la somme de",
        _ => "Arrêté le présent bon à la somme de",
    };

    public static IEnumerable<ColonneTableau> Colonnes(TypeModele type, ModelesImpression r)
    {
        if (r.ColonneCode) yield return new ColonneTableau { Champ = "code", Titre = r.LibelleCode, Largeur = 20 };
        yield return new ColonneTableau { Champ = "designation", Titre = r.LibelleDesignation, Largeur = type == TypeModele.BonLivraison ? 54 : 64 };
        if (r.ColonneReference) yield return new ColonneTableau { Champ = "reference", Titre = r.LibelleReference, Largeur = 25 };
        if (type == TypeModele.BonLivraison && r.ColonneEmplacementBL) yield return new ColonneTableau { Champ = "emplacement", Titre = "Empl.", Largeur = 21 };
        yield return new ColonneTableau { Champ = "quantite", Titre = r.LibelleQuantite, Largeur = 12, Alignement = AlignementTexte.Droite };
        yield return new ColonneTableau { Champ = "prix", Titre = r.LibellePrix, Largeur = 22, Alignement = AlignementTexte.Droite, Condition = "document.chiffre" };
        if (r.ColonneRemise) yield return new ColonneTableau { Champ = "remise", Titre = r.LibelleRemise, Largeur = 15, Alignement = AlignementTexte.Droite, Condition = "document.chiffre & lignes.remise" };
        yield return new ColonneTableau { Champ = "montant", Titre = r.LibelleMontant, Largeur = 30, Alignement = AlignementTexte.Droite, Condition = "document.chiffre" };
    }

    /// <summary>Documents d'achat et de stock (étape 5) : le tiers est le fournisseur, pas de montant en lettres.</summary>
    public static bool EstAchat(TypeModele type) => type is TypeModele.BonCommande or TypeModele.BonReception or TypeModele.RetourFournisseur or TypeModele.BonSortie or TypeModele.BonTransfert;

    private static IEnumerable<ColonneTableau> ColonnesAchat(TypeModele type, ModelesImpression r)
    {
        if (type == TypeModele.BonTransfert)
        {
            yield return new ColonneTableau { Champ = "code", Titre = r.LibelleCode, Largeur = 24 };
            yield return new ColonneTableau { Champ = "designation", Titre = r.LibelleDesignation, Largeur = 70 };
            yield return new ColonneTableau { Champ = "quantite", Titre = r.LibelleQuantite, Largeur = 14, Alignement = AlignementTexte.Droite };
            yield return new ColonneTableau { Champ = "source", Titre = "Pris en", Largeur = 26 };
            yield return new ColonneTableau { Champ = "emplacement", Titre = "Rangé en", Largeur = 26 };
            yield return new ColonneTableau { Champ = "montant", Titre = "Valeur", Largeur = 30, Alignement = AlignementTexte.Droite, Condition = "document.chiffre" };
            yield break;
        }
        yield return new ColonneTableau { Champ = "code", Titre = r.LibelleCode, Largeur = 20 };
        yield return new ColonneTableau { Champ = "designation", Titre = r.LibelleDesignation, Largeur = type == TypeModele.BonReception ? 52 : 62 };
        if (type != TypeModele.BonSortie) yield return new ColonneTableau { Champ = "reference", Titre = "Réf. fournisseur", Largeur = 28 };
        if (type == TypeModele.BonReception)
        {
            yield return new ColonneTableau { Champ = "commande", Titre = "Cmdé", Largeur = 12, Alignement = AlignementTexte.Droite, Condition = "document.origine" };
            yield return new ColonneTableau { Champ = "quantite", Titre = "Reçu", Largeur = 12, Alignement = AlignementTexte.Droite };
            yield return new ColonneTableau { Champ = "emplacement", Titre = "Ranger en", Largeur = 22 };
        }
        else yield return new ColonneTableau { Champ = "quantite", Titre = r.LibelleQuantite, Largeur = 12, Alignement = AlignementTexte.Droite };
        yield return new ColonneTableau { Champ = "prix", Titre = type == TypeModele.BonSortie ? "Valeur unit." : "Prix unit.", Largeur = 22, Alignement = AlignementTexte.Droite, Condition = "document.chiffre" };
        if (type is TypeModele.BonCommande or TypeModele.BonReception)
            yield return new ColonneTableau { Champ = "remise", Titre = r.LibelleRemise, Largeur = 14, Alignement = AlignementTexte.Droite, Condition = "document.chiffre & lignes.remise" };
        yield return new ColonneTableau { Champ = "montant", Titre = r.LibelleMontant, Largeur = 28, Alignement = AlignementTexte.Droite, Condition = "document.chiffre" };
    }

    private static IEnumerable<LigneTotal> LignesTotauxAchat(TypeModele type)
    {
        if (type == TypeModele.BonReception)
        {
            yield return new LigneTotal { Champ = "total.marchandise", Libelle = "Marchandise", Condition = "total.frais" };
            yield return new LigneTotal { Champ = "total.frais", Libelle = "Frais d'approche", SiNonNul = true };
        }
        yield return new LigneTotal
        {
            Champ = type == TypeModele.BonReception ? "total.marchandise" : "total.net", Fort = true,
            Libelle = type switch
            {
                TypeModele.BonCommande => "TOTAL DE LA COMMANDE",
                TypeModele.BonReception => "TOTAL MARCHANDISE",
                TypeModele.RetourFournisseur => "MONTANT DU RETOUR",
                TypeModele.BonTransfert => "VALEUR TRANSFÉRÉE",
                _ => "VALEUR SORTIE",
            },
        };
    }

    private static (string? Gauche, string? Droite) SignaturesAchat(TypeModele type) => type switch
    {
        TypeModele.BonReception => ("Réceptionné par (nom, date, signature)", "Le livreur"),
        TypeModele.RetourFournisseur => ("Le magasin (cachet et signature)", "Reçu par le fournisseur"),
        TypeModele.BonSortie => ("Établi par", "Visa du gérant"),
        TypeModele.BonTransfert => ("Expédié par (nom, date, signature)", "Reçu par (nom, date, signature)"),
        _ => (null, null),
    };

    private static IEnumerable<ColonneTableau> ColonnesReleve() =>
    [
        new() { Champ = "date", Titre = "Date", Largeur = 22 },
        new() { Champ = "piece", Titre = "Pièce", Largeur = 30 },
        new() { Champ = "libelle", Titre = "Libellé", Largeur = 66 },
        new() { Champ = "debit", Titre = "Débit", Largeur = 24, Alignement = AlignementTexte.Droite },
        new() { Champ = "credit", Titre = "Crédit", Largeur = 24, Alignement = AlignementTexte.Droite },
        new() { Champ = "solde", Titre = "Solde", Largeur = 24, Alignement = AlignementTexte.Droite },
    ];

    private static IEnumerable<LigneTotal> LignesTotaux(TypeModele type)
    {
        yield return new LigneTotal { Champ = "total.brut", Libelle = "Total", Condition = "total.detail" };
        yield return new LigneTotal { Champ = "total.remise", Libelle = "Remise", SiNonNul = true };
        yield return new LigneTotal { Champ = "total.consigne", Libelle = "Consignes", SiNonNul = true };
        yield return new LigneTotal { Champ = "total.acompte", Libelle = "Acomptes déduits", SiNonNul = true };
        yield return new LigneTotal { Champ = "total.net", Libelle = type == TypeModele.Avoir ? "MONTANT DE L'AVOIR" : "NET À PAYER", Fort = true };
        if (type == TypeModele.Facture)
        {
            yield return new LigneTotal { Champ = "total.paye", Libelle = "Déjà payé", Condition = "total.partiel" };
            yield return new LigneTotal { Champ = "total.reste", Libelle = "Reste à payer", Condition = "total.partiel" };
        }
    }
}
