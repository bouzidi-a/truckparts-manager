using System.Globalization;
using System.Text;

namespace TruckParts.Services.Impression;

/// <summary>Une variable proposée dans le sélecteur de l'éditeur (docs/11 §5).</summary>
public sealed record VariableInfo(string Code, string Libelle, string Groupe, string Exemple)
{
    public string Balise => "{" + Code + "}";
}

/// <summary>
/// Variables des modèles : catalogue (pour le sélecteur) et remplacement dans un texte.
/// Syntaxe : <c>{client.nom}</c> ; un morceau entre crochets <c>[Tél. {magasin.tel}]</c> ne s'imprime que si
/// ses variables ont une valeur. Une variable inconnue reste écrite telle quelle, pour que l'erreur se voie.
/// </summary>
public static class Variables
{
    public static IReadOnlyList<VariableInfo> Catalogue { get; } =
    [
        new("magasin.nom", "Nom du magasin", "Magasin", "SARL Pièces Poids Lourds"),
        new("magasin.forme", "Forme juridique", "Magasin", "SARL"),
        new("magasin.activite", "Activité", "Magasin", "Pièces de rechange poids lourds"),
        new("magasin.adresse", "Adresse", "Magasin", "Route nationale 5"),
        new("magasin.ville", "Ville", "Magasin", "Sétif"),
        new("magasin.tel", "Téléphone", "Magasin", "036 00 00 00"),
        new("magasin.tel2", "Deuxième téléphone", "Magasin", "0550 00 00 00"),
        new("magasin.email", "E-mail", "Magasin", "contact@magasin.dz"),
        new("magasin.rc", "RC (registre du commerce)", "Magasin", "19/00-0000000B21"),
        new("magasin.nif", "NIF", "Magasin", "000019000000000"),
        new("magasin.nis", "NIS", "Magasin", "000019000000000"),
        new("magasin.ai", "Article d'imposition (AI)", "Magasin", "19000000000"),
        new("magasin.rib", "RIB / CCP", "Magasin", "000 00000 0000000000 00"),
        new("magasin.capital", "Capital social", "Magasin", "1 000 000 DA"),
        new("magasin.logo", "Logo (image)", "Magasin", "logo.png"),
        new("magasin.nom_ar", "Nom du magasin en arabe", "Arabe", "شركة قطع غيار الشاحنات"),
        new("magasin.activite_ar", "Activité en arabe", "Arabe", "بيع قطع غيار الوزن الثقيل"),
        new("magasin.adresse_ar", "Adresse en arabe", "Arabe", "الطريق الوطني رقم 5، سطيف"),
        new("document.titre_ar", "Type du document en arabe", "Arabe", "فاتورة"),
        new("total.lettres_ar", "Net à payer en lettres arabes", "Arabe", "مائة وأربعة آلاف ومائة دينار جزائري"),
        new("phrase.lettres_ar", "« Arrêtée la présente… » en arabe", "Arabe", "أوقفت هذه الفاتورة عند مبلغ"),

        new("document.titre", "Type du document", "Document", "Facture"),
        new("document.numero", "Numéro", "Document", "FA-2026-00042"),
        new("document.date", "Date", "Document", "15/10/2026"),
        new("document.heure", "Heure", "Document", "10:45"),
        new("document.echeance", "Date d'échéance", "Document", "14/11/2026"),
        new("document.validite", "Valable jusqu'au", "Document", "14/11/2026"),
        new("document.origine", "Document d'origine", "Document", "DV-2026-00012"),
        new("document.repris", "Documents repris (facture récapitulative)", "Document", "BL-2026-00031, BL-2026-00035"),
        new("document.facture", "Facturé sur", "Document", "FA-2026-00050"),
        new("document.acomptes", "Factures d'acompte (versées ou déduites)", "Document", "FAC-2026-00003"),
        new("document.note", "Note du document", "Document", "Livraison par transporteur"),
        new("document.chiffre", "Document avec les prix (oui / vide)", "Document", "oui"),
        new("document.reference_fournisseur", "N° du BL ou de la facture du fournisseur", "Document", "BL 4512"),
        new("document.motif", "Motif (retour, sortie)", "Document", "Pièce défectueuse"),

        new("client.nom", "Nom du client", "Client", "Transports Hamdi SARL"),
        new("client.code", "Code client", "Client", "CLI-00012"),
        new("client.adresse", "Adresse du client", "Client", "Zone industrielle, Sétif"),
        new("client.identifiants", "RC, NIF, NIS, AI du client", "Client", "RC 19/00-1234567B21 · NIF 001919012345678"),
        new("client.telephone", "Téléphone du client", "Client", "0661 00 00 00"),

        new("vehicule.modele", "Modèle du camion", "Camion", "Renault Trucks Premium"),
        new("vehicule.immatriculation", "Immatriculation", "Camion", "12345 116 19"),
        new("vehicule.vin", "VIN (n° de châssis)", "Camion", "VF622GVA000012345"),

        new("total.brut", "Total avant remise", "Totaux", "97 000,00"),
        new("total.remise", "Remise", "Totaux", "500,00"),
        new("total.consigne", "Consignes", "Totaux", "8 000,00"),
        new("total.acompte", "Acomptes déduits", "Totaux", "-20 000,00"),
        new("total.marchandise", "Marchandise (achat)", "Totaux", "180 000,00"),
        new("total.frais", "Frais d'approche (achat)", "Totaux", "48 600,00"),
        new("total.net", "Net à payer", "Totaux", "104 100,00"),
        new("total.lettres", "Net à payer en lettres", "Totaux", "cent quatre mille cent dinars algériens"),
        new("total.paye", "Déjà payé", "Totaux", "50 000,00"),
        new("total.reste", "Reste à payer", "Totaux", "54 100,00"),

        new("paiement.mode", "Mode de paiement", "Paiement", "Espèces"),
        new("vendeur.nom", "Vendeur (établi par)", "Paiement", "karim"),

        new("releve.periode", "Période du relevé", "Relevé", "du 01/09/2026 au 30/09/2026"),
        new("releve.ouverture", "Solde d'ouverture", "Relevé", "12 000,00"),
        new("releve.solde", "Solde de clôture", "Relevé", "45 300,00"),
        new("releve.au", "Date de clôture", "Relevé", "30/09/2026"),
        new("releve.du0a30", "Dû depuis 0 à 30 jours", "Relevé", "20 000,00"),
        new("releve.du31a60", "Dû depuis 31 à 60 jours", "Relevé", "15 300,00"),
        new("releve.du61a90", "Dû depuis 61 à 90 jours", "Relevé", "10 000,00"),
        new("releve.duplus90", "Dû depuis plus de 90 jours", "Relevé", "0,00"),

        new("garantie.designation", "Pièce garantie", "Garantie", "Démarreur 24 V Bosch"),
        new("garantie.code", "Code de la pièce", "Garantie", "DEM-024"),
        new("garantie.reference", "Référence OE", "Garantie", "0001241002"),
        new("garantie.serie", "Numéro de série", "Garantie", "SN 4471-2290"),
        new("garantie.debut", "Date d'achat", "Garantie", "15/10/2026"),
        new("garantie.fin", "Fin de la garantie", "Garantie", "14/10/2027"),
        new("garantie.mois", "Durée (mois)", "Garantie", "12"),
        new("garantie.document", "Document de vente", "Garantie", "FA-2026-00042"),
        new("garantie.conditions", "Conditions de la garantie", "Garantie", "La garantie couvre…"),
        new("relance.objet", "Objet de la lettre", "Relance", "Rappel de paiement"),
        new("relance.texte", "Texte de la lettre", "Relance", "Madame, Monsieur, …"),
        new("relance.niveau", "Niveau (1, 2, 3)", "Relance", "1"),
        new("relance.montant", "Somme due", "Relance", "54 100,00"),
        new("relance.date_limite", "Payer avant le", "Relance", "23/10/2026"),
        new("relance.delai", "Délai accordé (jours)", "Relance", "8"),
        new("page", "Numéro de la page", "Page", "1"),
        new("pages", "Nombre de pages", "Page", "2"),
        new("date.impression", "Date d'impression", "Page", "15/10/2026"),
    ];

    /// <summary>Champs d'une ligne du tableau (colonnes possibles).</summary>
    public static IReadOnlyList<VariableInfo> ChampsLigne { get; } =
    [
        new("numero", "N° de ligne", "Ligne", "1"),
        new("code", "Code article", "Ligne", "EMB-430"),
        new("designation", "Désignation", "Ligne", "Kit d'embrayage Ø430"),
        new("reference", "Référence OE", "Ligne", "5001866352"),
        new("emplacement", "Emplacement", "Ligne", "A-03-2-05"),
        new("source", "Pris en (transfert)", "Ligne", "RES-02"),
        new("commande", "Quantité commandée (réception)", "Ligne", "20"),
        new("quantite", "Quantité", "Ligne", "1"),
        new("prix", "Prix unitaire", "Ligne", "72 000,00"),
        new("remise", "Remise %", "Ligne", "10"),
        new("montant", "Montant", "Ligne", "72 000,00"),
        new("consigne", "Consigne unitaire", "Ligne", "8 000,00"),
        new("date", "Date (relevé)", "Relevé", "02/09/2026"),
        new("piece", "Pièce (relevé)", "Relevé", "FA-2026-00042"),
        new("libelle", "Libellé (relevé)", "Relevé", "Facture"),
        new("debit", "Débit (relevé)", "Relevé", "72 000,00"),
        new("credit", "Crédit (relevé)", "Relevé", "50 000,00"),
        new("solde", "Solde (relevé)", "Relevé", "34 000,00"),
        new("echeance", "Échéance (relance)", "Relance", "14/09/2026"),
        new("reste", "Reste dû (relance)", "Relance", "18 500,00"),
        new("retard", "Jours de retard (relance)", "Relance", "31"),
    ];

    private static readonly HashSet<string> Connues =
        Catalogue.Select(v => v.Code).Concat(["lignes.remise", "total.detail", "total.partiel", "releve.oui"]).ToHashSet();

    public static bool EstConnue(string code) => Connues.Contains(code);

    /// <summary>Codes des variables écrites dans un texte (sans les accolades).</summary>
    public static IEnumerable<string> Trouver(string? texte)
    {
        if (string.IsNullOrEmpty(texte)) yield break;
        var debut = -1;
        for (var i = 0; i < texte.Length; i++)
        {
            if (texte[i] == '{') debut = i;
            else if (texte[i] == '}' && debut >= 0)
            {
                var code = texte[(debut + 1)..i].Trim();
                if (code.Length > 0) yield return code;
                debut = -1;
            }
        }
    }

    /// <summary>
    /// Remplace les variables. Avec <paramref name="masquerLignesVides"/>, une ligne qui contenait des variables et
    /// qui ne contient plus rien d'utile disparaît ; les séparateurs « · » et « — » en début ou fin de ligne sont enlevés.
    /// </summary>
    public static string Remplacer(string? texte, Func<string, string?> valeur, bool masquerLignesVides = true)
    {
        if (string.IsNullOrEmpty(texte)) return "";
        var resultat = new StringBuilder();
        var lignes = Segments(texte, valeur).Split('\n');
        var premiere = true;
        foreach (var brute in lignes)
        {
            var ligne = brute.TrimEnd('\r');
            var avecVariable = ligne.Contains('\u0001');
            ligne = ligne.Replace("\u0001", "");
            if (masquerLignesVides && avecVariable)
            {
                ligne = NettoyerSeparateurs(ligne);
                if (string.IsNullOrWhiteSpace(ligne)) continue;
            }
            if (!premiere) resultat.Append('\n');
            resultat.Append(ligne);
            premiere = false;
        }
        return resultat.ToString();
    }

    public static string Remplacer(string? texte, IReadOnlyDictionary<string, string> valeurs, bool masquerLignesVides = true) =>
        Remplacer(texte, c => valeurs.TryGetValue(c, out var v) ? v : null, masquerLignesVides);

    /// <summary>
    /// Remplace variables et crochets ; marque d'un caractère \u0001 les lignes qui avaient une variable (vide ou non)
    /// pour que <see cref="Remplacer(string?, Func{string, string?}, bool)"/> sache lesquelles peuvent disparaître.
    /// </summary>
    private static string Segments(string texte, Func<string, string?> valeur)
    {
        var sortie = new StringBuilder();
        var i = 0;
        while (i < texte.Length)
        {
            var c = texte[i];
            if (c == '[')
            {
                var fin = Fermeture(texte, i);
                if (fin > i)
                {
                    var interieur = texte[(i + 1)..fin];
                    var variables = Trouver(interieur).ToList();
                    var rempli = Segments(interieur, valeur);
                    // Un crochet sans variable, ou dont une variable est vide, ne s'imprime pas.
                    var garde = variables.Count > 0 && variables.All(v => !string.IsNullOrWhiteSpace(valeur(v)) || !EstConnue(v) && valeur(v) is null);
                    if (garde) sortie.Append(rempli);
                    else sortie.Append('\u0001');
                    i = fin + 1;
                    continue;
                }
            }
            if (c == '{')
            {
                var fin = texte.IndexOf('}', i + 1);
                if (fin > i)
                {
                    var code = texte[(i + 1)..fin].Trim();
                    var v = valeur(code);
                    if (v is null && !EstConnue(code)) sortie.Append(texte, i, fin - i + 1);
                    else sortie.Append('\u0001').Append(v);
                    i = fin + 1;
                    continue;
                }
            }
            sortie.Append(c);
            i++;
        }
        return sortie.ToString();
    }

    private static int Fermeture(string texte, int ouverture)
    {
        var niveau = 0;
        for (var i = ouverture; i < texte.Length; i++)
        {
            if (texte[i] == '[') niveau++;
            else if (texte[i] == ']' && --niveau == 0) return i;
        }
        return -1;
    }

    private static readonly string[] Separateurs = ["·", "—", ","];

    private static string NettoyerSeparateurs(string ligne)
    {
        var avant = "";
        while (avant != ligne)
        {
            avant = ligne;
            var t = ligne.Trim();
            foreach (var sep in Separateurs)
            {
                if (t.StartsWith(sep, StringComparison.Ordinal)) t = t[sep.Length..].TrimStart();
                if (t.EndsWith(sep, StringComparison.Ordinal)) t = t[..^sep.Length].TrimEnd();
            }
            // Un libellé seul (« Tél. : », « NIF ») suivi de rien.
            if (t.EndsWith(':')) t = "";
            ligne = t;
        }
        return ligne;
    }
}

/// <summary>Nombres et dates imprimés à la française : « 12 345,00 », « 15/10/2026 ».</summary>
public static class FormatImpression
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly NumberFormatInfo Nombres = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = " " };

    public static string Montant(decimal valeur) => valeur.ToString("#,0.00", Nombres);
    public static string Quantite(decimal valeur) => valeur.ToString("#,0.###", Nombres);

    public static string Date(DateTime? utc, TimeZoneInfo? fuseau = null) =>
        utc is { } d ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(d, DateTimeKind.Utc), fuseau ?? TimeZoneInfo.Local).ToString("dd/MM/yyyy", Fr) : "";

    public static string Heure(DateTime? utc, TimeZoneInfo? fuseau = null) =>
        utc is { } d ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(d, DateTimeKind.Utc), fuseau ?? TimeZoneInfo.Local).ToString("HH:mm", Fr) : "";
}
