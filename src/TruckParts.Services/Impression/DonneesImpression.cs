using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Achats;
using TruckParts.Services.Ventes;

namespace TruckParts.Services.Impression;

/// <summary>Une ligne du tableau : ses champs (code, désignation, montant…) déjà mis en forme.</summary>
public sealed record LigneImpression(IReadOnlyDictionary<string, string> Champs, decimal Montant, bool AvecConsigne = false);

/// <summary>
/// Ce qu'un modèle imprime : les valeurs des variables, les lignes du tableau et les montants (pour cacher les totaux nuls).
/// Construit depuis un document, un relevé, ou un exemple pour l'éditeur.
/// </summary>
public sealed class DonneesImpression
{
    public Dictionary<string, string> Valeurs { get; } = [];
    public Dictionary<string, decimal> Montants { get; } = [];
    public List<LigneImpression> Lignes { get; } = [];

    /// <summary>Réimpression : ajoute le filigrane DUPLICATA.</summary>
    public bool Duplicata { get; set; }

    /// <summary>Montant écrit en lettres sur le document (le même en français et en arabe).</summary>
    public decimal? MontantLettres { get; private set; }

    public string? Valeur(string code) => Valeurs.TryGetValue(code, out var v) ? v : code switch
    {
        // Variables arabes calculées à la demande, depuis leurs équivalents français.
        "document.titre_ar" => Arabe.TitreDocument(Valeur("document.titre")),
        "total.lettres_ar" => MontantLettres is { } m ? MontantEnLettresArabe.Ecrire(m) : null,
        "phrase.lettres_ar" => Arabe.PhraseLettres(Valeur("document.titre") ?? ""),
        _ => null,
    };

    /// <summary>
    /// Vrai si la condition est vide, ou si la variable a une valeur non vide (et non nulle pour un montant).
    /// « ! » devant une variable inverse ; « a &amp; b » demande les deux.
    /// </summary>
    public bool Remplit(string? condition)
    {
        if (string.IsNullOrWhiteSpace(condition)) return true;
        foreach (var partie in condition.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var c = partie;
            var non = c.StartsWith('!');
            if (non) c = c[1..].Trim();
            var vrai = Montants.TryGetValue(c, out var m) ? m != 0 : !string.IsNullOrWhiteSpace(Valeur(c));
            if (vrai == non) return false;
        }
        return true;
    }

    // ---------- Constructions ----------

    public static DonneesImpression Depuis(DocumentDetail d, SocieteInfo societe, TimeZoneInfo? fuseau = null)
    {
        var donnees = new DonneesImpression { Duplicata = d.NombreImpressions > 0 };
        donnees.Magasin(societe);
        var v = donnees.Valeurs;
        var avecPrix = d.Type != TypeDocument.BonLivraison || d.Chiffre;
        v["document.titre"] = Libelles.Document(d.Type);
        v["document.numero"] = d.Numero ?? "(brouillon)";
        v["document.date"] = FormatImpression.Date(d.DateUtc, fuseau);
        v["document.heure"] = FormatImpression.Heure(d.DateUtc, fuseau);
        v["document.echeance"] = d.DateEcheanceUtc is { } e && d.SensSolde > 0 ? FormatImpression.Date(e, fuseau) : "";
        v["document.validite"] = d.DateValiditeUtc is { } val && TypesDocument.EstOffre(d.Type) ? FormatImpression.Date(val, fuseau) : "";
        v["document.origine"] = d.OrigineNumero ?? "";
        v["document.repris"] = string.Join(", ", d.NumerosRepris);
        v["document.facture"] = d.FactureNumero ?? "";
        v["document.note"] = d.Note ?? "";
        v["document.chiffre"] = avecPrix ? "oui" : "";
        v["client.nom"] = d.ClientNom;
        v["client.code"] = d.ClientCode ?? "";
        v["client.adresse"] = d.ClientAdresse ?? "";
        v["client.identifiants"] = d.ClientIdentifiants ?? "";
        v["client.telephone"] = "";
        v["vehicule.modele"] = d.Vehicule?.ModeleNom ?? "";
        v["vehicule.immatriculation"] = d.Vehicule?.Immatriculation ?? "";
        v["vehicule.vin"] = d.Vehicule?.Vin ?? "";
        v["vendeur.nom"] = d.NomUtilisateur;
        v["paiement.mode"] = d.Paiements.Count > 0
            ? string.Join(", ", d.Paiements.Select(p => p.ModeLibelle + (p.NumeroCheque is null ? "" : $" n° {p.NumeroCheque}")).Distinct())
            : d.SensSolde > 0 ? "à crédit" : "";

        var partiel = d.Type == TypeDocument.Facture && d.SensSolde > 0 && d.Paye != 0;
        donnees.Total("total.brut", d.TotalBrut);
        donnees.Total("total.remise", -d.TotalRemise);
        donnees.Total("total.consigne", d.TotalConsigne);
        donnees.Total("total.acompte", -d.TotalAcomptes);
        v["document.acomptes"] = d.NumerosAcomptes is { Count: > 0 } acomptes ? string.Join(", ", acomptes) : "";
        donnees.Total("total.net", d.NetAPayer);
        donnees.Total("total.paye", partiel ? Math.Abs(d.Paye) : 0);
        donnees.Total("total.reste", partiel ? d.Reste : 0);
        v["total.lettres"] = d.MontantEnLettres;
        donnees.MontantLettres = d.NetAPayer;
        v["total.detail"] = d.TotalRemise > 0 || d.TotalConsigne > 0 || d.TotalAcomptes != 0 ? "oui" : "";
        v["total.partiel"] = partiel ? "oui" : "";
        v["lignes.remise"] = d.Lignes.Any(l => l.RemisePct > 0) ? "oui" : "";

        var numero = 0;
        foreach (var l in d.Lignes)
        {
            donnees.Lignes.Add(new LigneImpression(new Dictionary<string, string>
            {
                ["numero"] = (++numero).ToString(),
                ["code"] = l.Code,
                ["designation"] = l.Designation,
                ["reference"] = l.Reference ?? "",
                ["emplacement"] = l.Emplacement ?? "",
                ["quantite"] = FormatImpression.Quantite(l.Quantite),
                ["prix"] = FormatImpression.Montant(l.PrixUnitaire),
                ["remise"] = l.RemisePct > 0 ? FormatImpression.Quantite(l.RemisePct) : "",
                ["montant"] = FormatImpression.Montant(l.Total),
                ["consigne"] = FormatImpression.Montant(l.ConsigneUnitaire),
            }, l.Total, l.ConsigneUnitaire > 0 && avecPrix));
        }
        donnees.Valeurs["date.impression"] = FormatImpression.Date(DateTime.UtcNow, fuseau);
        return donnees;
    }

    public static DonneesImpression Depuis(Releve r, SocieteInfo societe, DateTime maintenantUtc, TimeZoneInfo? fuseau = null)
    {
        var donnees = new DonneesImpression();
        donnees.Magasin(societe);
        var v = donnees.Valeurs;
        var au = r.AuUtc is { } fin ? FormatImpression.Date(fin.AddDays(-1), fuseau) : FormatImpression.Date(maintenantUtc, fuseau);
        v["document.titre"] = "Relevé de compte";
        v["document.numero"] = "";
        v["document.date"] = FormatImpression.Date(maintenantUtc, fuseau);
        v["document.chiffre"] = "oui";
        v["client.nom"] = r.ClientNom;
        v["releve.oui"] = "oui";
        v["releve.periode"] = $"du {(r.DuUtc is { } du ? FormatImpression.Date(du, fuseau) : "début")} au {au}";
        v["releve.au"] = au;
        donnees.Total("releve.ouverture", r.SoldeOuverture);
        donnees.Total("releve.solde", r.SoldeCloture);
        donnees.Total("releve.du0a30", r.Du0a30);
        donnees.Total("releve.du31a60", r.Du31a60);
        donnees.Total("releve.du61a90", r.Du61a90);
        donnees.Total("releve.duplus90", r.DuPlus90);
        donnees.Total("total.net", r.SoldeCloture);
        v["total.lettres"] = MontantEnLettres.Ecrire(r.SoldeCloture);
        donnees.MontantLettres = r.SoldeCloture;

        donnees.Lignes.Add(new LigneImpression(new Dictionary<string, string>
        {
            ["libelle"] = "Solde d'ouverture",
            ["solde"] = FormatImpression.Montant(r.SoldeOuverture),
        }, 0));
        foreach (var l in r.Lignes)
        {
            donnees.Lignes.Add(new LigneImpression(new Dictionary<string, string>
            {
                ["date"] = FormatImpression.Date(l.DateUtc, fuseau),
                ["piece"] = l.Piece,
                ["libelle"] = l.Libelle,
                ["debit"] = l.Debit == 0 ? "" : FormatImpression.Montant(l.Debit),
                ["credit"] = l.Credit == 0 ? "" : FormatImpression.Montant(l.Credit),
                ["solde"] = FormatImpression.Montant(l.Solde),
            }, l.Debit - l.Credit));
        }
        v["date.impression"] = FormatImpression.Date(maintenantUtc, fuseau);
        return donnees;
    }

    /// <summary>Document d'achat ou de stock (étape 5) : le fournisseur prend la place du client.</summary>
    public static DonneesImpression Depuis(AchatDetail d, SocieteInfo societe, TimeZoneInfo? fuseau = null)
    {
        var donnees = new DonneesImpression { Duplicata = d.NombreImpressions > 0 };
        donnees.Magasin(societe);
        var v = donnees.Valeurs;
        v["document.titre"] = d.TypeLibelle;
        v["document.numero"] = d.Numero ?? "(brouillon)";
        v["document.date"] = FormatImpression.Date(d.DateUtc, fuseau);
        v["document.heure"] = FormatImpression.Heure(d.DateUtc, fuseau);
        v["document.echeance"] = FormatImpression.Date(d.DateEcheanceUtc, fuseau);
        v["document.validite"] = FormatImpression.Date(d.DateLivraisonPrevueUtc, fuseau);
        v["document.origine"] = d.CommandeNumero ?? "";
        v["document.repris"] = string.Join(", ", d.NumerosLies);
        v["document.facture"] = d.FactureNumero ?? "";
        v["document.note"] = d.Note ?? "";
        v["document.chiffre"] = "oui";
        v["document.reference_fournisseur"] = d.ReferenceFournisseur ?? "";
        v["document.motif"] = d.Motif ?? "";
        v["client.nom"] = d.Type == Domain.Entities.TypeAchat.Sortie ? d.Motif ?? "" : d.FournisseurNom;
        v["client.code"] = d.FournisseurCode ?? "";
        v["client.adresse"] = d.FournisseurAdresse ?? "";
        v["client.identifiants"] = d.FournisseurIdentifiants ?? "";
        v["vendeur.nom"] = d.NomUtilisateur;
        donnees.Total("total.marchandise", d.TotalMarchandise);
        donnees.Total("total.frais", d.TotalFrais);
        donnees.Total("total.net", d.Montant);
        v["total.lettres"] = MontantEnLettres.Ecrire(d.Montant);
        donnees.MontantLettres = d.Montant;
        v["lignes.remise"] = d.Lignes.Any(l => l.RemisePct > 0) ? "oui" : "";
        var numero = 0;
        foreach (var l in d.Lignes)
        {
            donnees.Lignes.Add(new LigneImpression(new Dictionary<string, string>
            {
                ["numero"] = (++numero).ToString(),
                ["code"] = l.Code,
                ["designation"] = l.Designation,
                ["reference"] = l.ReferenceFournisseur ?? "",
                ["emplacement"] = l.Emplacement ?? "",
                ["quantite"] = FormatImpression.Quantite(l.Quantite),
                ["commande"] = l.QuantiteCommandee > 0 ? FormatImpression.Quantite(l.QuantiteCommandee) : "",
                ["prix"] = FormatImpression.Montant(l.PrixUnitaire),
                ["remise"] = l.RemisePct > 0 ? FormatImpression.Quantite(l.RemisePct) : "",
                ["montant"] = FormatImpression.Montant(l.Total),
            }, l.Total));
        }
        v["date.impression"] = FormatImpression.Date(DateTime.UtcNow, fuseau);
        return donnees;
    }

    /// <summary>Bon de transfert : sans valeur imprimée par défaut (« document.chiffre » vide), les deux dépôts à la place du fournisseur.</summary>
    public static DonneesImpression Depuis(Stock.BonTransfertDetail b, SocieteInfo societe, bool chiffre = false, TimeZoneInfo? fuseau = null)
    {
        var donnees = new DonneesImpression { Duplicata = b.NombreImpressions > 0 };
        donnees.Magasin(societe);
        var v = donnees.Valeurs;
        v["document.titre"] = "Bon de transfert";
        v["document.numero"] = b.Numero;
        v["document.date"] = FormatImpression.Date(b.DateUtc, fuseau);
        v["document.heure"] = FormatImpression.Heure(b.DateUtc, fuseau);
        v["document.note"] = b.Note ?? "";
        v["document.chiffre"] = chiffre ? "oui" : "";
        v["client.nom"] = $"{b.DepotSourceNom} → {b.DepotDestinationNom}";
        v["client.adresse"] = $"De : {b.DepotSourceCode}{(string.IsNullOrWhiteSpace(b.DepotSourceAdresse) ? "" : " — " + b.DepotSourceAdresse)}\n" +
                              $"Vers : {b.DepotDestinationCode}{(string.IsNullOrWhiteSpace(b.DepotDestinationAdresse) ? "" : " — " + b.DepotDestinationAdresse)}";
        v["client.identifiants"] = string.IsNullOrWhiteSpace(b.Transporteur) ? "" : $"Transport : {b.Transporteur}";
        v["vendeur.nom"] = b.NomUtilisateur;
        donnees.Total("total.net", b.Valeur);
        v["total.lettres"] = MontantEnLettres.Ecrire(b.Valeur);
        donnees.MontantLettres = b.Valeur;
        v["lignes.remise"] = "";
        var numero = 0;
        foreach (var l in b.Lignes)
            donnees.Lignes.Add(new LigneImpression(new Dictionary<string, string>
            {
                ["numero"] = (++numero).ToString(),
                ["code"] = l.Code,
                ["designation"] = l.Designation,
                ["quantite"] = FormatImpression.Quantite(l.Quantite),
                ["source"] = l.EmplacementSource,
                ["emplacement"] = l.EmplacementDestination,
                ["prix"] = FormatImpression.Montant(l.CoutUnitaire),
                ["montant"] = FormatImpression.Montant(l.Valeur),
            }, l.Valeur));
        v["date.impression"] = FormatImpression.Date(DateTime.UtcNow, fuseau);
        return donnees;
    }

    public static DonneesImpression Depuis(CertificatDetail c, SocieteInfo societe, string? vendeur = null, TimeZoneInfo? fuseau = null)
    {
        var donnees = new DonneesImpression { Duplicata = c.NombreImpressions > 0 };
        donnees.Magasin(societe);
        var v = donnees.Valeurs;
        v["document.titre"] = "Certificat de garantie";
        v["document.numero"] = c.Numero;
        v["document.date"] = FormatImpression.Date(c.CreeLeUtc, fuseau);
        v["client.nom"] = c.ClientNom;
        v["client.adresse"] = c.ClientAdresse ?? "";
        v["vendeur.nom"] = vendeur ?? c.NomUtilisateur;
        v["garantie.designation"] = c.Designation;
        v["garantie.code"] = c.Code;
        v["garantie.reference"] = c.Reference ?? "";
        v["garantie.serie"] = c.NumeroSerie ?? "";
        v["garantie.debut"] = FormatImpression.Date(c.DateDebutUtc, fuseau);
        v["garantie.fin"] = FormatImpression.Date(c.DateFinUtc, fuseau);
        v["garantie.mois"] = c.Mois.ToString();
        v["garantie.document"] = c.DocumentNumero;
        v["garantie.conditions"] = c.Conditions;
        v["date.impression"] = FormatImpression.Date(DateTime.UtcNow, fuseau);
        return donnees;
    }

    public static DonneesImpression Depuis(LettreRelance l, SocieteInfo societe, TimeZoneInfo? fuseau = null)
    {
        var donnees = new DonneesImpression();
        donnees.Magasin(societe);
        var v = donnees.Valeurs;
        v["document.titre"] = "Lettre de relance";
        v["document.numero"] = "";
        v["document.date"] = FormatImpression.Date(l.Relance.DateUtc, fuseau);
        v["client.nom"] = l.Relance.ClientNom;
        v["client.adresse"] = l.ClientAdresse ?? "";
        v["client.identifiants"] = l.ClientIdentifiants ?? "";
        v["vendeur.nom"] = l.Relance.NomUtilisateur;
        v["relance.objet"] = l.Objet;
        v["relance.texte"] = l.Texte;
        v["relance.niveau"] = l.Relance.Niveau.ToString();
        v["relance.date_limite"] = FormatImpression.Date(l.DateLimiteUtc, fuseau);
        donnees.Total("relance.montant", l.Relance.MontantEchu);
        donnees.Total("total.net", l.Relance.MontantEchu);
        foreach (var d in l.Documents)
            donnees.Lignes.Add(new LigneImpression(new Dictionary<string, string>
            {
                ["piece"] = d.Numero, ["date"] = FormatImpression.Date(d.DateUtc, fuseau), ["echeance"] = FormatImpression.Date(d.EcheanceUtc, fuseau),
                ["retard"] = d.JoursRetard.ToString(), ["montant"] = FormatImpression.Montant(d.Montant), ["reste"] = FormatImpression.Montant(d.Reste),
            }, d.Reste));
        v["date.impression"] = FormatImpression.Date(DateTime.UtcNow, fuseau);
        return donnees;
    }

    /// <summary>
    /// Données d'exemple de l'éditeur : le vrai magasin, un client et des pièces inventés.
    /// <paramref name="nombreLignes"/> permet de voir la suite sur plusieurs pages.
    /// </summary>
    public static DonneesImpression Exemple(TypeModele type, SocieteInfo societe, int nombreLignes = 3)
    {
        if (type == TypeModele.Releve)
        {
            var debut = new DateTime(2026, 9, 1, 8, 0, 0, DateTimeKind.Utc);
            var lignes = new List<LigneReleve>();
            decimal solde = 12_000;
            for (var i = 0; i < Math.Max(nombreLignes, 1); i++)
            {
                var facture = i % 2 == 0;
                var montant = facture ? 18_500 + i * 1_000 : 10_000;
                solde += facture ? montant : -montant;
                lignes.Add(new LigneReleve(debut.AddDays(i * 2), facture ? $"FA-2026-{40 + i:00000}" : $"RG-2026-{20 + i:00000}",
                    facture ? "Facture" : "Règlement — espèces", facture ? montant : 0, facture ? 0 : montant, solde));
            }
            return Depuis(new Releve(0, "Transports Hamdi SARL", debut, debut.AddDays(30), 12_000, lignes, solde, solde * 0.6m, solde * 0.4m, 0, 0),
                societe, debut.AddDays(30));
        }

        if (type == TypeModele.CertificatGarantie)
        {
            var achat = DateTime.UtcNow.Date;
            return Depuis(new CertificatDetail(0, $"GR-{achat.Year}-00042", 0, $"FA-{achat.Year}-00042", 0, "DEM-024", "Démarreur 24 V Renault Premium DXi", "0001241002",
                0, "Transports Hamdi SARL", "Zone industrielle, Sétif", "SN 4471-2290", achat, 12, achat.AddMonths(12).AddDays(-1),
                new ReglagesApresVente().ConditionsGarantie, "karim", DateTime.UtcNow, 0, null), societe);
        }
        if (type == TypeModele.LettreRelance)
        {
            var jour = DateTime.UtcNow.Date;
            var reglages = new ReglagesApresVente();
            var docs = Enumerable.Range(0, Math.Max(nombreLignes, 1)).Select(i => new DocumentEchu(i, $"FA-{jour.Year}-{30 + i:00000}", jour.AddDays(-75 + i * 9),
                jour.AddDays(-45 + i * 9), 18_500 + i * 1_200, 18_500 + i * 1_200, 45 - i * 9)).ToList();
            var montant = docs.Sum(d => d.Reste);
            var valeurs = new Dictionary<string, string>
            {
                ["relance.montant"] = FormatImpression.Montant(montant), ["relance.date_limite"] = FormatImpression.Date(jour.AddDays(8)), ["relance.delai"] = "8",
            };
            return Depuis(new LettreRelance(new RelanceResume(0, 0, "Transports Hamdi SARL", 1, jour, montant, "", "karim"), "Zone industrielle, Sétif",
                "RC 19/00-1234567B21 · NIF 001919012345678", reglages.ObjetNiveau1, Variables.Remplacer(reglages.TexteNiveau1, valeurs, false), jour.AddDays(8), docs, null), societe);
        }
        if (type == TypeModele.BonTransfert)
        {
            var jourBt = DateTime.UtcNow;
            var lignesBt = Enumerable.Range(0, Math.Max(nombreLignes, 1)).Select(i => (i % 3) switch
            {
                0 => new Stock.LigneTransfertDetail(i, "FH-001", "Filtre à huile", 20, "RES-02", "DEP2-REC", 550),
                1 => new Stock.LigneTransfertDetail(i, "EMB-430", "Kit d'embrayage Ø430", 2, "A-03-2-05", "R-01-1", 38_000),
                _ => new Stock.LigneTransfertDetail(i, "PL-220", "Jeu de plaquettes de frein avant", 6, "B-12-1-02", "R-02-3", 6_200),
            }).ToList();
            return Depuis(new Stock.BonTransfertDetail(0, $"BT-{jourBt.Year}-00007", jourBt, "MAG", "Magasin principal", "Route de Bougaâ, Sétif", "DEP2", "Dépôt d'El Eulma",
                "Zone d'activité, El Eulma", "Camion du magasin — Mourad", null, "karim", 0, null, lignesBt), societe);
        }
        if (ModelesDepart.EstAchat(type))
        {
            var typeAchat = type switch
            {
                TypeModele.BonCommande => Domain.Entities.TypeAchat.Commande,
                TypeModele.RetourFournisseur => Domain.Entities.TypeAchat.Retour,
                TypeModele.BonSortie => Domain.Entities.TypeAchat.Sortie,
                _ => Domain.Entities.TypeAchat.Reception,
            };
            var lignesAchat = Enumerable.Range(0, Math.Max(nombreLignes, 1)).Select(i => (i % 3) switch
            {
                0 => new LigneAchatDetail(i, 1, "FH-001", "Filtre à huile", "SPD-7420541379", 20, 550, 0, 11_000, 0, 550, "CPT-01-3", null, true, 0, 20),
                1 => new LigneAchatDetail(i, 2, "EMB-430", "Kit d'embrayage Ø430", "SPD-5001866352", 2, 40_000, 5, 76_000, 0, 38_000, "A-03-2-05", null, true, 0, 2),
                _ => new LigneAchatDetail(i, 3, "PL-220", "Jeu de plaquettes de frein avant", "SPD-21496550", 6, 6_200, 0, 37_200, 0, 6_200, "B-12-1-02", null, true, 0, 6),
            }).ToList();
            var totalAchat = lignesAchat.Sum(l => l.Total);
            var maintenantAchat = DateTime.UtcNow;
            var detailAchat = new AchatDetail(0, typeAchat, Domain.Entities.StatutAchat.Valide,
                $"{Domain.Entities.TypesAchat.Prefixe(typeAchat)}-{maintenantAchat.Year}-00042", maintenantAchat, 0,
                "Sétif Pièces Distribution", "Zone industrielle, Sétif", "RC 19/00-7654321B19 · NIF 001919098765432", "FRS-00003", "BL 4512",
                typeAchat == Domain.Entities.TypeAchat.Reception ? "BCF-2026-00017" : null, null, [], null, maintenantAchat.Date.AddDays(10), "DA", 1,
                totalAchat, typeAchat == Domain.Entities.TypeAchat.Reception ? 3_500 : 0, 0, totalAchat, 1, null, 0,
                typeAchat == Domain.Entities.TypeAchat.Sortie ? "Usage interne (camion du magasin)" : typeAchat == Domain.Entities.TypeAchat.Retour ? "Pièce défectueuse" : null,
                null, "karim", false, null, lignesAchat, [], 0, null);
            return Depuis(detailAchat, societe);
        }

        var typeDocument = type switch
        {
            TypeModele.BonLivraison => TypeDocument.BonLivraison,
            TypeModele.Devis => TypeDocument.Devis,
            TypeModele.Proforma => TypeDocument.Proforma,
            TypeModele.Avoir => TypeDocument.Avoir,
            TypeModele.CommandeClient => TypeDocument.CommandeClient,
            TypeModele.FactureAcompte => TypeDocument.FactureAcompte,
            _ => TypeDocument.Facture,
        };
        var pieces = new (string Code, string Designation, string Reference, string Emplacement, decimal Qte, decimal Prix, decimal Remise, decimal Consigne)[]
        {
            ("EMB-430", "Kit d'embrayage Ø430 Renault Premium DXi11", "5001866352", "A-03-2-05", 1, 72_000, 0, 8_000),
            ("FH-001", "Filtre à huile", "7420541379", "CPT-01-3", 4, 1_250, 10, 0),
            ("PL-220", "Jeu de plaquettes de frein avant", "21496550", "B-12-1-02", 2, 9_800, 0, 0),
            ("CR-118", "Courroie d'alternateur", "20466446", "C-02-4-01", 1, 3_400, 0, 0),
            ("JT-905", "Joint de culasse MAN TGA D2066", "51039010319", "A-07-1-03", 1, 14_500, 5, 0),
            ("AM-210", "Amortisseur de cabine arrière", "1424456", "B-04-2-07", 2, 6_900, 0, 0),
        };
        var lignesDoc = new List<LigneDetail>();
        for (var i = 0; i < Math.Max(nombreLignes, 1); i++)
        {
            var p = pieces[i % pieces.Length];
            var total = Math.Round(p.Qte * p.Prix * (1 - p.Remise / 100), 2);
            lignesDoc.Add(new LigneDetail(i + 1, i + 1, p.Code, p.Designation, p.Reference, p.Emplacement, p.Qte, p.Prix, p.Remise, p.Consigne, total, 0, true));
        }
        var brut = lignesDoc.Sum(l => l.Quantite * l.PrixUnitaire);
        var consigne = lignesDoc.Sum(l => l.ConsigneUnitaire * l.Quantite);
        var net = lignesDoc.Sum(l => l.Total) + consigne;
        var maintenant = DateTime.UtcNow;
        var sens = type == TypeModele.Avoir ? -1 : TypesDocument.EstVente(typeDocument) ? 1 : 0;
        var detail = new DocumentDetail(0, typeDocument, StatutDocument.Valide, $"{TypesDocument.Prefixe(typeDocument)}-{maintenant.Year}-00042", maintenant, 0,
            "Transports Hamdi SARL", "Zone industrielle, Sétif", "RC 19/00-1234567B21 · NIF 001919012345678", false, "karim", true,
            maintenant.Date.AddDays(15), maintenant.Date.AddDays(30), null, type == TypeModele.Avoir ? "FA-2026-00040" : null, null, [],
            brut, brut - lignesDoc.Sum(l => l.Total), consigne, net, sens, 0, lignesDoc, [], 0,
            new Tiers.VehiculeSaisie(null, "12345 116 19", "VF622GVA000012345", null, 2008, "DXi11", null, "Renault Trucks Premium"), null, "CLI-00012");
        return Depuis(detail, societe);
    }

    private void Magasin(SocieteInfo s)
    {
        Valeurs["magasin.nom"] = s.RaisonSociale;
        Valeurs["magasin.forme"] = s.FormeJuridique;
        Valeurs["magasin.activite"] = s.Activite;
        Valeurs["magasin.adresse"] = s.Adresse;
        Valeurs["magasin.ville"] = s.Ville;
        Valeurs["magasin.tel"] = s.Telephone;
        Valeurs["magasin.tel2"] = s.Telephone2;
        Valeurs["magasin.email"] = s.Email;
        Valeurs["magasin.rc"] = s.Rc;
        Valeurs["magasin.nif"] = s.Nif;
        Valeurs["magasin.nis"] = s.Nis;
        Valeurs["magasin.ai"] = s.ArticleImposition;
        Valeurs["magasin.rib"] = s.Rib;
        Valeurs["magasin.capital"] = s.CapitalSocial;
        Valeurs["magasin.logo"] = s.LogoFichier ?? "";
        Valeurs["magasin.nom_ar"] = s.RaisonSocialeArabe;
        Valeurs["magasin.activite_ar"] = s.ActiviteArabe;
        Valeurs["magasin.adresse_ar"] = s.AdresseArabe;
    }

    private void Total(string code, decimal montant)
    {
        Montants[code] = montant;
        Valeurs[code] = FormatImpression.Montant(montant);
    }
}
