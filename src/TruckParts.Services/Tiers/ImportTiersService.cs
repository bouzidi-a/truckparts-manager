using Microsoft.EntityFrameworkCore;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Excel;
using TruckParts.Services.Securite;

namespace TruckParts.Services.Tiers;

public enum TypeTiers
{
    Clients,
    Fournisseurs,
}

/// <summary>Une ligne du fichier Excel de clients ou de fournisseurs, lue et vérifiée.</summary>
public sealed class LigneTiers
{
    public int NumeroLigne { get; init; }
    public string? Code { get; set; }
    public string? Nom { get; set; }

    /// <summary>Textes des colonnes simples (contact, adresse, identifiants…), par clé de colonne.</summary>
    public Dictionary<string, string?> Textes { get; } = [];
    public TypeClient? TypeClient { get; set; }
    public NiveauPrix? NiveauPrix { get; set; }
    public decimal? RemisePct { get; set; }
    public decimal? Plafond { get; set; }
    public int? Delai { get; set; }
    public bool? Bloque { get; set; }
    public bool? EstImport { get; set; }
    public decimal? SoldeInitial { get; set; }

    public string? Telephone => Textes.GetValueOrDefault("Telephone");
    public string? Ville => Textes.GetValueOrDefault("Ville");

    /// <summary>Client ou fournisseur déjà en base, trouvé par son code ou, sans code, par son nom.</summary>
    public int? ExistantId { get; set; }
    public bool Existe => ExistantId is not null;
    public List<string> Erreurs { get; } = [];
    public bool Valide => Erreurs.Count == 0;
    public string Statut => !Valide ? "Erreur" : Existe ? "Existe déjà" : "Nouveau";
    public string ErreursTexte => string.Join(" ; ", Erreurs);
}

public sealed record ApercuTiers(
    TypeTiers Type, string Fichier, IReadOnlyList<string> ColonnesReconnues, IReadOnlyList<string> ColonnesIgnorees, IReadOnlyList<LigneTiers> Lignes)
{
    public int Valides => Lignes.Count(l => l.Valide);
    public int EnErreur => Lignes.Count(l => !l.Valide);
    public int Nouveaux => Lignes.Count(l => l.Valide && !l.Existe);
    public int Existants => Lignes.Count(l => l.Valide && l.Existe);
    public decimal TotalSoldes => Lignes.Where(l => l.Valide).Sum(l => l.SoldeInitial ?? 0);
}

public sealed record BilanTiers(int Crees, int MisAJour, int Ignores);

/// <summary>
/// Reprise des clients et fournisseurs existants depuis Excel, avec leurs soldes initiaux (docs/06 étape 3).
/// Exige « tiers.gerer » et « tiers.conditions » (le fichier fixe des soldes et des conditions de vente).
/// </summary>
public sealed class ImportTiersService(
    IDbContextFactory<TruckPartsDbContext> fabrique,
    SessionUtilisateur session,
    AuditService audit,
    ParametresService parametres,
    TimeProvider horloge)
{
    public const int MaximumLignes = 20_000;

    private static readonly ColonneImport[] ColonnesCommunes =
    [
        new("Contact", "Contact", "M. Benali", "CONTACT", "INTERLOCUTEUR", "RESPONSABLE"),
        new("Telephone", "Téléphone", "0550 12 34 56", "TELEPHONE", "TEL", "MOBILE", "PORTABLE", "TELEPHONE1", "TEL1", "GSM"),
        new("Telephone2", "Téléphone 2", "021 23 45 67", "TELEPHONE2", "TEL2", "FIXE", "FAX"),
        new("Email", "E-mail", "contact@exemple.dz", "EMAIL", "MAIL", "COURRIEL", "ADRESSEEMAIL"),
        new("Adresse", "Adresse", "Zone industrielle, lot 12", "ADRESSE"),
        new("Ville", "Ville / wilaya", "Sétif", "VILLE", "WILAYA", "COMMUNE", "VILLEWILAYA"),
        new("Rc", "RC", "19/00-1234567B21", "RC", "REGISTREDECOMMERCE", "NRC", "NUMERORC"),
        new("Nif", "NIF", "001919012345678", "NIF", "NUMEROIDENTIFICATIONFISCALE"),
        new("Nis", "NIS", "001919010012345", "NIS"),
        new("Ai", "AI", "19010123456", "AI", "ARTICLEIMPOSITION", "ARTICLEDIMPOSITION", "ARTIMPOSITION"),
        new("Notes", "Notes", "", "NOTES", "NOTE", "REMARQUE", "REMARQUES", "OBSERVATION", "OBSERVATIONS"),
    ];

    public static IReadOnlyList<ColonneImport> ColonnesClients { get; } =
    [
        new("Code", "Code", "CLI-00010", "CODE", "CODECLIENT", "NCLIENT", "NUMEROCLIENT"),
        new("Nom", "Nom / raison sociale", "Transports Hamdi SARL", "NOM", "RAISONSOCIALE", "CLIENT", "NOMCLIENT", "NOMRAISONSOCIALE", "DESIGNATION"),
        new("Type", "Type", "Transporteur", "TYPE", "TYPECLIENT", "CATEGORIE"),
        .. ColonnesCommunes,
        new("NiveauPrix", "Niveau de prix", "Garage", "NIVEAUPRIX", "NIVEAUDEPRIX", "TARIF"),
        new("Remise", "Remise %", "5", "REMISE", "REMISEPCT", "REMISEPOURCENT"),
        new("Plafond", "Plafond crédit", "300000", "PLAFOND", "PLAFONDCREDIT", "PLAFONDDECREDIT", "CREDITMAX"),
        new("Delai", "Délai paiement (jours)", "30", "DELAI", "DELAIPAIEMENT", "DELAIDEPAIEMENT", "DELAIPAIEMENTJOURS"),
        new("Bloque", "Bloqué", "non", "BLOQUE", "BLOCAGE"),
        new("Solde", "Solde initial", "125000", "SOLDE", "SOLDEINITIAL", "CREANCE", "DOIT", "RESTEAPAYER"),
    ];

    public static IReadOnlyList<ColonneImport> ColonnesFournisseurs { get; } =
    [
        new("Code", "Code", "FRS-00010", "CODE", "CODEFOURNISSEUR", "NFOURNISSEUR"),
        new("Nom", "Nom / raison sociale", "Pièces Poids Lourds Europe", "NOM", "RAISONSOCIALE", "FOURNISSEUR", "NOMFOURNISSEUR", "NOMRAISONSOCIALE", "DESIGNATION"),
        .. ColonnesCommunes,
        new("Pays", "Pays", "Algérie", "PAYS"),
        new("Import", "Import", "non", "IMPORT", "ETRANGER", "IMPORTATION"),
        new("Devise", "Devise", "DA", "DEVISE", "MONNAIE"),
        new("Delai", "Délai livraison (jours)", "7", "DELAI", "DELAILIVRAISON", "DELAIDELIVRAISON", "DELAILIVRAISONJOURS"),
        new("Conditions", "Conditions de paiement", "30 jours fin de mois", "CONDITIONSPAIEMENT", "CONDITIONSDEPAIEMENT", "PAIEMENT", "CONDITIONS"),
        new("Rib", "RIB", "00799999000123456789", "RIB", "COMPTEBANCAIRE"),
        new("Solde", "Solde initial", "80000", "SOLDE", "SOLDEINITIAL", "DETTE", "ONLUIDOIT", "RESTEAPAYER"),
    ];

    public static IReadOnlyList<ColonneImport> Colonnes(TypeTiers type) => type == TypeTiers.Clients ? ColonnesClients : ColonnesFournisseurs;

    private static readonly string[] ClesTexte = ["Contact", "Telephone", "Telephone2", "Email", "Adresse", "Ville", "Rc", "Nif", "Nis", "Ai", "Notes", "Pays", "Devise", "Conditions", "Rib"];

    public static void CreerModele(string chemin, TypeTiers type) =>
        LecteurExcel.CreerModele(chemin, type == TypeTiers.Clients ? "Clients" : "Fournisseurs", Colonnes(type));

    public async Task<Resultat<ApercuTiers>> AnalyserAsync(string chemin, TypeTiers type)
    {
        if (!PeutImporter()) return Resultat<ApercuTiers>.Echec("Vous n'avez pas le droit d'importer des clients ou des fournisseurs.");
        var lecture = LecteurExcel.Lire(chemin, Colonnes(type), ["Nom", "Code"], MaximumLignes);
        if (!lecture.Ok) return Resultat<ApercuTiers>.Echec(lecture.Erreur!);
        var feuille = lecture.Valeur!;

        await using var db = await fabrique.CreateDbContextAsync();
        var existants = type == TypeTiers.Clients
            ? (await db.Clients.Select(c => new { c.Id, c.Code, c.NomRecherche }).ToListAsync()).Select(e => (e.Id, e.Code, e.NomRecherche)).ToList()
            : (await db.Fournisseurs.Select(f => new { f.Id, f.Code, f.NomRecherche }).ToListAsync()).Select(e => (e.Id, e.Code, e.NomRecherche)).ToList();
        var parCode = existants.GroupBy(e => e.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
        var parNom = existants.GroupBy(e => e.NomRecherche).ToDictionary(g => g.Key, g => g.First().Id);

        var lignes = new List<LigneTiers>();
        var vus = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var ligneExcel in feuille.Lignes)
        {
            var ligne = Analyser(ligneExcel, type);
            var cle = ligne.Code ?? Normalisation.Texte(ligne.Nom);
            if (cle.Length > 0)
            {
                if (vus.TryGetValue(cle, out var premiere)) ligne.Erreurs.Add($"{(ligne.Code is null ? "Nom" : "Code")} déjà présent à la ligne {premiere}.");
                else vus[cle] = ligne.NumeroLigne;
            }
            if (ligne.Code is not null && parCode.TryGetValue(ligne.Code, out var idCode)) ligne.ExistantId = idCode;
            else if (ligne.Code is null && ligne.Nom is not null && parNom.TryGetValue(Normalisation.Texte(ligne.Nom), out var idNom)) ligne.ExistantId = idNom;
            if (!ligne.Existe && ligne.Nom is null) ligne.Erreurs.Add("Nom obligatoire pour un nouveau tiers.");
            lignes.Add(ligne);
        }
        return Resultat<ApercuTiers>.Succes(new ApercuTiers(type, Path.GetFileName(chemin), feuille.ColonnesReconnues, feuille.ColonnesIgnorees, lignes));
    }

    public async Task<Resultat<BilanTiers>> ImporterAsync(ApercuTiers apercu, bool mettreAJourExistants)
    {
        if (!PeutImporter()) return Resultat<BilanTiers>.Echec("Vous n'avez pas le droit d'importer des clients ou des fournisseurs.");
        var aImporter = apercu.Lignes.Where(l => l.Valide && (mettreAJourExistants || !l.Existe)).ToList();
        if (aImporter.Count == 0) return Resultat<BilanTiers>.Echec("Aucune ligne à importer.");

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var tarifs = await parametres.LireAsync<TarifsClients>(ClesParametres.TarifsClients);
        int crees = 0, misAJour = 0;

        await using var db = await fabrique.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var l in aImporter)
        {
            string? T(string cle) => l.Textes.GetValueOrDefault(cle);
            if (apercu.Type == TypeTiers.Clients)
            {
                Client c;
                if (l.ExistantId is { } id) c = await db.Clients.SingleAsync(x => x.Id == id);
                else
                {
                    var type = l.TypeClient ?? TypeClient.Particulier;
                    var tarif = tarifs.Pour(type);
                    c = new Client
                    {
                        Code = l.Code ?? await Codes.ProchainAsync(db, "CLI", ClientService.PrefixeCode, 5,
                            code => db.Clients.AnyAsync(x => x.Code == code)),
                        Type = type, NiveauPrix = tarif.NiveauPrix, RemisePct = tarif.RemisePct, CreeLeUtc = maintenant,
                    };
                    db.Clients.Add(c);
                }
                if (l.Nom is not null) { c.Nom = l.Nom; c.NomRecherche = Normalisation.Texte(l.Nom); }
                if (l.TypeClient is { } t) c.Type = t;
                c.Contact = T("Contact") ?? c.Contact;
                c.Telephone = T("Telephone") ?? c.Telephone;
                c.Telephone2 = T("Telephone2") ?? c.Telephone2;
                c.TelephonesRecherche = $"{Normalisation.Chiffres(c.Telephone)} {Normalisation.Chiffres(c.Telephone2)}".Trim();
                c.Email = T("Email") ?? c.Email;
                c.Adresse = T("Adresse") ?? c.Adresse;
                c.Ville = T("Ville") ?? c.Ville;
                c.Rc = T("Rc")?.ToUpperInvariant() ?? c.Rc;
                c.Nif = T("Nif")?.ToUpperInvariant() ?? c.Nif;
                c.Nis = T("Nis")?.ToUpperInvariant() ?? c.Nis;
                c.Ai = T("Ai")?.ToUpperInvariant() ?? c.Ai;
                c.Notes = T("Notes") ?? c.Notes;
                if (l.NiveauPrix is { } n) c.NiveauPrix = n;
                if (l.RemisePct is { } r) c.RemisePct = r;
                if (l.Plafond is { } p) c.PlafondCredit = p;
                if (l.Delai is { } d) c.DelaiPaiementJours = d;
                if (l.Bloque is { } b && !c.EstComptoir) c.Bloque = b;
                if (l.SoldeInitial is { } s) c.SoldeInitial = s;
                c.ModifieLeUtc = maintenant;
            }
            else
            {
                Fournisseur f;
                if (l.ExistantId is { } id) f = await db.Fournisseurs.SingleAsync(x => x.Id == id);
                else
                {
                    f = new Fournisseur
                    {
                        Code = l.Code ?? await Codes.ProchainAsync(db, "FRS", FournisseurService.PrefixeCode, 5,
                            code => db.Fournisseurs.AnyAsync(x => x.Code == code)),
                        CreeLeUtc = maintenant,
                    };
                    db.Fournisseurs.Add(f);
                }
                if (l.Nom is not null) { f.Nom = l.Nom; f.NomRecherche = Normalisation.Texte(l.Nom); }
                f.Contact = T("Contact") ?? f.Contact;
                f.Telephone = T("Telephone") ?? f.Telephone;
                f.Telephone2 = T("Telephone2") ?? f.Telephone2;
                f.TelephonesRecherche = $"{Normalisation.Chiffres(f.Telephone)} {Normalisation.Chiffres(f.Telephone2)}".Trim();
                f.Email = T("Email") ?? f.Email;
                f.Adresse = T("Adresse") ?? f.Adresse;
                f.Ville = T("Ville") ?? f.Ville;
                f.Pays = T("Pays") ?? f.Pays;
                f.Devise = T("Devise")?.ToUpperInvariant() ?? f.Devise;
                if (l.EstImport is { } import) f.EstImport = import;
                else if (T("Pays") is { } pays && Normalisation.Cle(pays) is not ("ALGERIE" or "DZ" or "DZA")) f.EstImport = true;
                if (l.Delai is { } d) f.DelaiLivraisonJours = d;
                f.ConditionsPaiement = T("Conditions") ?? f.ConditionsPaiement;
                f.Rc = T("Rc")?.ToUpperInvariant() ?? f.Rc;
                f.Nif = T("Nif")?.ToUpperInvariant() ?? f.Nif;
                f.Nis = T("Nis")?.ToUpperInvariant() ?? f.Nis;
                f.Ai = T("Ai")?.ToUpperInvariant() ?? f.Ai;
                f.Rib = T("Rib") ?? f.Rib;
                f.Notes = T("Notes") ?? f.Notes;
                if (l.SoldeInitial is { } s) f.SoldeInitial = s;
                f.ModifieLeUtc = maintenant;
            }
            if (l.Existe) misAJour++;
            else crees++;
            if ((crees + misAJour) % 500 == 0) await db.SaveChangesAsync();
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        var bilan = new BilanTiers(crees, misAJour, apercu.Lignes.Count - aImporter.Count);
        var soldes = aImporter.Sum(l => l.SoldeInitial ?? 0);
        await audit.EnregistrerAsync(AuditActions.TiersImportes, apercu.Type == TypeTiers.Clients ? "Client" : "Fournisseur", null,
            $"{apercu.Fichier} : {crees} créé(s), {misAJour} mis à jour, {bilan.Ignores} ignoré(s), soldes initiaux {TiersAudit.Montant(soldes)}");
        return Resultat<BilanTiers>.Succes(bilan);
    }

    private bool PeutImporter() => session.Peut(Permissions.TiersGerer) && session.Peut(Permissions.TiersConditions);

    private static LigneTiers Analyser(LigneExcel x, TypeTiers type)
    {
        var l = new LigneTiers { NumeroLigne = x.Numero };
        decimal? D(string cle, string nom, bool negatifPermis = false)
        {
            if (!x.Valeurs.TryGetValue(cle, out var v) || LecteurExcel.Texte(v) is null) return null;
            var d = LecteurExcel.Nombre(v);
            if (d is null) l.Erreurs.Add($"{nom} : « {LecteurExcel.Texte(v)} » n'est pas un nombre.");
            else if (d < 0 && !negatifPermis) l.Erreurs.Add($"{nom} ne peut pas être négatif.");
            return d;
        }

        var code = x.Texte("Code");
        l.Code = code is null ? null : ClientService.NormaliserCode(code);
        if (l.Code?.Length > 20) l.Erreurs.Add("Code trop long (20 caractères au plus).");
        l.Nom = x.Texte("Nom");
        if (l.Nom?.Length > 150) l.Erreurs.Add("Nom trop long (150 caractères au plus).");
        if (l.Nom is null && l.Code is null) l.Erreurs.Add("Ni code ni nom.");
        foreach (var cle in ClesTexte) l.Textes[cle] = x.Texte(cle);
        if (l.Textes["Email"] is { } email && !email.Contains('@')) l.Erreurs.Add($"E-mail « {email} » invalide.");

        // Le solde peut être négatif (le client a un avoir, ou le fournisseur nous doit).
        l.SoldeInitial = D("Solde", "Solde initial", negatifPermis: true);
        var delai = D("Delai", "Délai");
        if (delai is { } dl)
        {
            if (dl > 365 || dl != Math.Floor(dl)) l.Erreurs.Add("Délai : nombre de jours entier, de 0 à 365.");
            else l.Delai = (int)dl;
        }

        if (type == TypeTiers.Clients)
        {
            if (x.Texte("Type") is { } t)
            {
                l.TypeClient = Libelles.LireTypeClient(t);
                if (l.TypeClient is null) l.Erreurs.Add($"Type « {t} » inconnu (Particulier, Garage, Transporteur ou Revendeur).");
            }
            if (x.Texte("NiveauPrix") is { } n)
            {
                l.NiveauPrix = Libelles.LireNiveauPrix(n);
                if (l.NiveauPrix is null) l.Erreurs.Add($"Niveau de prix « {n} » inconnu (Détail, Garage ou Revendeur).");
            }
            l.RemisePct = D("Remise", "Remise");
            if (l.RemisePct > 100) l.Erreurs.Add("La remise est un pourcentage de 0 à 100.");
            l.Plafond = D("Plafond", "Plafond crédit");
            if (x.Texte("Bloque") is { } b)
            {
                l.Bloque = LecteurExcel.LireOuiNon(b);
                if (l.Bloque is null) l.Erreurs.Add($"Bloqué : « {b} » doit être oui ou non.");
            }
        }
        else
        {
            if (x.Texte("Import") is { } i)
            {
                l.EstImport = LecteurExcel.LireOuiNon(i);
                if (l.EstImport is null) l.Erreurs.Add($"Import : « {i} » doit être oui ou non.");
            }
            if (l.Textes["Devise"]?.Length > 5) l.Erreurs.Add("Devise : 3 lettres (DA, EUR, USD…).");
        }
        return l;
    }
}
