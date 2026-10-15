using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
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

    public string? Valeur(string code) => Valeurs.TryGetValue(code, out var v) ? v : null;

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
        donnees.Total("total.net", d.NetAPayer);
        donnees.Total("total.paye", partiel ? Math.Abs(d.Paye) : 0);
        donnees.Total("total.reste", partiel ? d.Reste : 0);
        v["total.lettres"] = d.MontantEnLettres;
        v["total.detail"] = d.TotalRemise > 0 || d.TotalConsigne > 0 ? "oui" : "";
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

        var typeDocument = type switch
        {
            TypeModele.BonLivraison => TypeDocument.BonLivraison,
            TypeModele.Devis => TypeDocument.Devis,
            TypeModele.Proforma => TypeDocument.Proforma,
            TypeModele.Avoir => TypeDocument.Avoir,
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
    }

    private void Total(string code, decimal montant)
    {
        Montants[code] = montant;
        Valeurs[code] = FormatImpression.Montant(montant);
    }
}
