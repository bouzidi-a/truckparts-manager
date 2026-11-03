using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.App.ViewModels;

/// <summary>Demande d'impression d'un document (ticket 80 mm ou A4 selon le type).</summary>
public sealed record ImprimerDocumentMessage(int DocumentId);

/// <summary>Bon de préparation d'un document de vente (lignes dans l'ordre de passage).</summary>
public sealed record ImprimerPreparationMessage(int DocumentId);

/// <summary>Demande d'impression d'un relevé de compte (modèle A4 « Relevé »).</summary>
public sealed record ImprimerReleveMessage(Releve Releve);

/// <summary>Ouvre les règlements sur un client.</summary>
public sealed record OuvrirReglementsMessage(int ClientId);

public sealed partial class DocumentListe(DocumentResume resume) : ObservableObject
{
    public DocumentResume Resume { get; } = resume;
    [ObservableProperty] private bool _coche;
}

public sealed partial class LigneAvoir(LigneDetail ligne) : ObservableObject
{
    public LigneDetail Ligne { get; } = ligne;
    public decimal Disponible => Ligne.Quantite - Ligne.QuantiteRetournee;
    [ObservableProperty] private decimal _quantite;
    [ObservableProperty] private bool _retourEnStock = true;
}

/// <summary>
/// Liste d'un type de document de vente (tickets, devis, proformas, BL, factures, avoirs) : recherche, détail,
/// impression, conversion d'un devis, facturation de tickets / BL, avoir, annulation d'un devis.
/// </summary>
public abstract partial class DocumentsViewModel : ModuleViewModel, IRecipient<DocumentValideMessage>
{
    private readonly VenteService _ventes;
    private readonly GarantieService _garanties;

    protected DocumentsViewModel(TypeDocument type, VenteService ventes, SessionUtilisateur session, GarantieService garanties)
    {
        Type = type;
        _ventes = ventes;
        _garanties = garanties;
        PeutVendre = session.Peut(Permissions.VentesVendre);
        PeutRembourser = session.Peut(Permissions.RembourserEspeces);
        WeakReferenceMessenger.Default.Register(this);
    }

    public TypeDocument Type { get; }
    public bool PeutVendre { get; }
    public bool PeutRembourser { get; }
    public string TitreListe => Traduction.T(Type switch
    {
        TypeDocument.Avoir => "Avoirs",
        TypeDocument.BonLivraison => "Bons de livraison",
        TypeDocument.Proforma => "Factures proforma",
        TypeDocument.CommandeClient => "Commandes clients",
        TypeDocument.FactureAcompte => "Factures d'acompte",
        TypeDocument.Devis => "Devis",
        TypeDocument.Facture => "Factures",
        TypeDocument.Ticket => "Tickets",
        _ => Libelles.Document(Type),
    });
    public bool EstOffre => TypesDocument.EstOffre(Type);
    public bool PeutFacturer => Type is TypeDocument.Ticket or TypeDocument.BonLivraison;
    public bool PeutFaireAvoir => TypesDocument.EstVente(Type) || Type == TypeDocument.FactureAcompte;
    public bool AfficheNonPayes => TypesDocument.EstVente(Type) || Type == TypeDocument.FactureAcompte;
    public bool PeutCommander => Type is TypeDocument.Devis or TypeDocument.Proforma;
    public bool EstFacture => Type == TypeDocument.Facture;

    [ObservableProperty] private LigneDetail? _ligneChoisie;
    [ObservableProperty] private bool _garantieVisible;
    [ObservableProperty] private string? _numeroSerie;
    [ObservableProperty] private int? _moisGarantie;
    public bool PeutGarantir => TypesDocument.EstVente(Type);
    [ObservableProperty] private bool _acompteVisible;
    [ObservableProperty] private decimal _montantAcompte;
    [ObservableProperty] private Choix<ModePaiement>? _modeAcompte;
    public IReadOnlyList<Choix<ModePaiement>> ModesAcompte { get; } = Libelles.ModesPaiement;

    /// <summary>« Acomptes versés : FAC-… (2 000,00 DA) » ou « Acomptes déduits : … » ; vide s'il n'y en a pas.</summary>
    public string TexteAcomptes => Detail is not { NumerosAcomptes.Count: > 0 } d ? ""
        : d.TotalAcomptes != 0 ? $"Acomptes déduits : {string.Join(", ", d.NumerosAcomptes)} ({d.TotalAcomptes:#,0.00} DA)"
        : $"Acomptes versés : {string.Join(", ", d.NumerosAcomptes)} ({d.AcomptesVerses:#,0.00} DA)";

    partial void OnDetailChanged(DocumentDetail? value) => OnPropertyChanged(nameof(TexteAcomptes));

    public ObservableCollection<DocumentListe> Liste { get; } = [];
    public ObservableCollection<LigneAvoir> LignesAvoir { get; } = [];

    [ObservableProperty] private DateTime? _du = DateTime.Today.AddDays(-30);
    [ObservableProperty] private DateTime? _au = DateTime.Today;
    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private bool _nonPayesSeulement;
    [ObservableProperty] private bool _nonFacturesSeulement;
    [ObservableProperty] private DocumentListe? _selection;
    [ObservableProperty] private DocumentDetail? _detail;
    [ObservableProperty] private string _resume = "";

    [ObservableProperty] private bool _avoirVisible;
    [ObservableProperty] private string? _motifAvoir;
    [ObservableProperty] private bool _rembourserEspeces;

    public override Task ChargerAsync() => RechercherAsync();

    public void Receive(DocumentValideMessage message) => _ = ExecuterAsync(RechercherAsync);

    partial void OnSelectionChanged(DocumentListe? value)
    {
        AvoirVisible = false;
        _ = ExecuterAsync(async () => Detail = value is null ? null : await _ventes.LireAsync(value.Resume.Id));
    }

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(RechercherAsync);

    [RelayCommand]
    private void Imprimer()
    {
        if (Detail is { } d) WeakReferenceMessenger.Default.Send(new ImprimerDocumentMessage(d.Id));
    }

    [RelayCommand]
    private void Preparer()
    {
        if (Detail is { } d) WeakReferenceMessenger.Default.Send(new ImprimerPreparationMessage(d.Id));
    }

    [RelayCommand]
    private Task Convertir(string? cible) => ExecuterAsync(async () =>
    {
        if (Detail is not { } d || !Enum.TryParse<TypeDocument>(cible, out var type)) return;
        var preparation = await _ventes.PreparerConversionAsync(d.Id, type);
        if (!preparation.Ok)
        {
            Erreur(preparation.Erreur!);
            return;
        }
        WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("vente-comptoir"));
        WeakReferenceMessenger.Default.Send(new ChargerVenteMessage(preparation.Valeur!, $"{d.TypeLibelle} {d.Numero}"));
    });

    [RelayCommand]
    private void PreparerGarantie()
    {
        if (LigneChoisie is null)
        {
            Erreur("Choisissez d'abord la ligne de la pièce garantie (dans la liste des lignes).");
            return;
        }
        NumeroSerie = null;
        MoisGarantie = null;
        GarantieVisible = true;
    }

    [RelayCommand]
    private void FermerGarantie() => GarantieVisible = false;

    /// <summary>Certificat de garantie de la pièce choisie (durée de la fiche article si vide).</summary>
    [RelayCommand]
    private Task CreerGarantie() => ExecuterAsync(async () =>
    {
        if (Detail is not { } d || LigneChoisie is not { } l) return;
        var r = await _garanties.CreerAsync(d.Id, l.Id, NumeroSerie, MoisGarantie);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        GarantieVisible = false;
        Succes($"Certificat de garantie créé pour {l.Code}.");
        WeakReferenceMessenger.Default.Send(new ImprimerGarantieMessage(r.Valeur));
    });

    [RelayCommand]
    private void PreparerAcompte()
    {
        if (Detail is not { } d) return;
        MontantAcompte = Math.Max(d.NetAPayer - d.AcomptesVerses, 0);
        ModeAcompte ??= ModesAcompte[0];
        AcompteVisible = true;
    }

    [RelayCommand]
    private void FermerAcompte() => AcompteVisible = false;

    /// <summary>Facture d'acompte sur la commande (ou le devis) affiché, encaissée tout de suite.</summary>
    [RelayCommand]
    private Task CreerAcompte() => ExecuterAsync(async () =>
    {
        if (Detail is not { } d || ModeAcompte is null) return;
        var r = await _ventes.CreerAcompteAsync(d.Id, MontantAcompte, [new PaiementSaisie(ModeAcompte.Valeur, MontantAcompte)]);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        AcompteVisible = false;
        var fac = await _ventes.LireAsync(r.Valeur);
        Succes($"Facture d'acompte {fac?.Numero} : {MontantAcompte:#,0.00} DA encaissés. Elle sera déduite de la facture finale.");
        WeakReferenceMessenger.Default.Send(new DocumentValideMessage(r.Valeur, TypeDocument.FactureAcompte));
        Detail = await _ventes.LireAsync(d.Id);
        if (Dialogues.Confirmer($"Imprimer la facture d'acompte {fac?.Numero} ?"))
            WeakReferenceMessenger.Default.Send(new ImprimerDocumentMessage(r.Valeur));
    });

    /// <summary>
    /// « Modifier » une facture : pas encore payée, elle s'ouvre au comptoir et la nouvelle l'annule et la remplace
    /// (facture rectificative). Déjà payée (ou reprise de BL, avec consignes…), elle est d'abord annulée par un avoir de
    /// toute la facture, puis rouverte au comptoir avec le même client et les mêmes lignes, à corriger et valider.
    /// </summary>
    [RelayCommand]
    private Task Rectifier() => ExecuterAsync(async () =>
    {
        if (Detail is not { } d) return;
        var r = await _ventes.PreparerRectificationAsync(d.Id);
        if (r.Ok)
        {
            WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("vente-comptoir"));
            WeakReferenceMessenger.Default.Send(new ChargerVenteMessage(r.Valeur!, $"Rectification de {d.Numero}"));
            return;
        }
        var copie = await _ventes.PreparerCopieAsync(d.Id);
        if (!copie.Ok)
        {
            Erreur(copie.Erreur!);
            return;
        }
        var rembourser = d.ClientEstComptoir && PeutRembourser;
        if (!Dialogues.Confirmer($"{r.Erreur}\n\nPour la modifier quand même : la facture {d.Numero} est annulée par un avoir (pièces remises en stock, montant "
                + (rembourser ? "rendu en espèces" : "mis au crédit du client") + "), puis rouverte au comptoir avec les mêmes pièces pour la corriger et la valider à nouveau.\n\nContinuer ?"))
            return;
        if (!await AnnulerParAvoirAsync(d, rembourser)) return;
        WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("vente-comptoir"));
        WeakReferenceMessenger.Default.Send(new ChargerVenteMessage(copie.Valeur!, $"Correction de {d.Numero}"));
    });

    /// <summary>Avoir de tout ce qui reste sur la facture : pièces remises en stock, montant rendu ou mis au crédit.</summary>
    private async Task<bool> AnnulerParAvoirAsync(DocumentDetail d, bool rembourser)
    {
        var lignes = d.Lignes.Where(l => l.Quantite - l.QuantiteRetournee > 0)
            .Select(l => new LigneSaisie(null, l.Quantite - l.QuantiteRetournee, RetourEnStock: true, LigneOrigineId: l.Id)).ToList();
        if (lignes.Count == 0)
        {
            Erreur("Tout a déjà été retourné sur cette facture.");
            return false;
        }
        var resultat = await _ventes.CreerAvoirAsync(d.Id, lignes, rembourser, $"Annulation de la facture {d.Numero}");
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return false;
        }
        var avoir = await _ventes.LireAsync(resultat.Valeur);
        Succes($"Facture {d.Numero} annulée par l'avoir {avoir?.Numero} ({avoir?.NetAPayer:#,0.00} DA).");
        WeakReferenceMessenger.Default.Send(new DocumentValideMessage(resultat.Valeur, TypeDocument.Avoir));
        Detail = await _ventes.LireAsync(d.Id);
        return true;
    }

    /// <summary>
    /// « Supprimer » une facture validée : la loi interdit d'effacer une facture numérotée, alors on crée l'avoir de toute
    /// la facture (pièces remises en stock, montant rendu en espèces au client comptoir ou mis à son crédit).
    /// </summary>
    [RelayCommand]
    private Task SupprimerFacture() => ExecuterAsync(async () =>
    {
        if (Detail is not { } d) return;
        var rembourser = d.ClientEstComptoir && PeutRembourser;
        if (!Dialogues.Confirmer($"Supprimer la facture {d.Numero} ?\n\nUne facture numérotée ne s'efface pas : un avoir de toute la facture est créé, "
                + "les pièces reviennent en stock et le montant est " + (rembourser ? "rendu en espèces." : "mis au crédit du client.")))
            return;
        await AnnulerParAvoirAsync(d, rembourser);
    });

    [RelayCommand]
    private Task Facturer() => ExecuterAsync(async () =>
    {
        var coches = Liste.Where(l => l.Coche).Select(l => l.Resume).ToList();
        if (coches.Count == 0 && Selection is { } s) coches.Add(s.Resume);
        if (coches.Count == 0)
        {
            Erreur("Cochez les documents à facturer (du même client).");
            return;
        }
        if (!Dialogues.Confirmer($"Créer une facture pour {string.Join(", ", coches.Select(c => c.Numero))} ?")) return;
        var resultat = await _ventes.FacturerAsync(coches.Select(c => c.Id).ToList());
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        var facture = await _ventes.LireAsync(resultat.Valeur);
        Succes($"Facture {facture?.Numero} créée.");
        WeakReferenceMessenger.Default.Send(new DocumentValideMessage(resultat.Valeur, TypeDocument.Facture));
        if (Dialogues.Confirmer($"Imprimer la facture {facture?.Numero} ?"))
            WeakReferenceMessenger.Default.Send(new ImprimerDocumentMessage(resultat.Valeur));
    });

    [RelayCommand]
    private Task AnnulerOffre() => ExecuterAsync(async () =>
    {
        if (Detail is not { } d || !Dialogues.Confirmer($"Annuler {d.TypeLibelle.ToLowerInvariant()} {d.Numero} ?")) return;
        if (Verifier(await _ventes.AnnulerOffreAsync(d.Id, "annulé par l'utilisateur"), $"{d.Numero} annulé.")) await RechercherAsync();
    });

    [RelayCommand]
    private void PreparerAvoir()
    {
        if (Detail is not { } d) return;
        LignesAvoir.Clear();
        foreach (var l in d.Lignes.Where(l => l.Quantite - l.QuantiteRetournee > 0)) LignesAvoir.Add(new LigneAvoir(l));
        if (LignesAvoir.Count == 0)
        {
            Erreur("Tout a déjà été retourné sur ce document.");
            return;
        }
        MotifAvoir = "";
        RembourserEspeces = false;
        AvoirVisible = true;
    }

    [RelayCommand]
    private void FermerAvoir() => AvoirVisible = false;

    [RelayCommand]
    private Task CreerAvoir() => ExecuterAsync(async () =>
    {
        if (Detail is not { } d) return;
        var lignes = LignesAvoir.Where(l => l.Quantite > 0)
            .Select(l => new LigneSaisie(null, l.Quantite, RetourEnStock: l.RetourEnStock, LigneOrigineId: l.Ligne.Id)).ToList();
        var resultat = await _ventes.CreerAvoirAsync(d.Id, lignes, RembourserEspeces, MotifAvoir);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        AvoirVisible = false;
        var avoir = await _ventes.LireAsync(resultat.Valeur);
        Succes($"Avoir {avoir?.Numero} créé : {avoir?.NetAPayer:#,0.00} DA " + (RembourserEspeces ? "rendus en espèces." : "au crédit du client."));
        WeakReferenceMessenger.Default.Send(new DocumentValideMessage(resultat.Valeur, TypeDocument.Avoir));
        Detail = await _ventes.LireAsync(d.Id);
        if (Dialogues.Confirmer($"Imprimer l'avoir {avoir?.Numero} ?"))
            WeakReferenceMessenger.Default.Send(new ImprimerDocumentMessage(resultat.Valeur));
    });

    [RelayCommand]
    private void Encaisser()
    {
        if (Detail is not { } d) return;
        WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("reglements"));
        WeakReferenceMessenger.Default.Send(new OuvrirReglementsMessage(d.ClientId));
    }

    private async Task RechercherAsync()
    {
        var liste = await _ventes.ListerAsync(new FiltreDocuments(Type, DuUtc: Du?.Date.ToUniversalTime(), AuUtc: Au?.Date.AddDays(1).ToUniversalTime(),
            Texte: Texte, NonPayesSeulement: NonPayesSeulement, NonFacturesSeulement: NonFacturesSeulement));
        var selection = Selection?.Resume.Id;
        Liste.Clear();
        foreach (var d in liste) Liste.Add(new DocumentListe(d));
        Selection = Liste.FirstOrDefault(l => l.Resume.Id == selection) ?? Liste.FirstOrDefault();
        var valides = liste.Where(d => d.Statut == StatutDocument.Valide).ToList();
        Resume = $"{liste.Count} {Traduction.T("document(s)")} · {Traduction.T("total")} {valides.Sum(d => d.NetAPayer):#,0.00} DA" +
                 (AfficheNonPayes ? $" · {Traduction.T("reste à encaisser")} {valides.Sum(d => Math.Max(d.Reste, 0)):#,0.00} DA" : "");
    }
}

public sealed class TicketsViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.Ticket, v, s, g);
public sealed class DevisViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.Devis, v, s, g);
public sealed class ProformasViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.Proforma, v, s, g);
public sealed class BonsLivraisonViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.BonLivraison, v, s, g);
public sealed class FacturesViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.Facture, v, s, g);
public sealed class AvoirsViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.Avoir, v, s, g);
public sealed class CommandesClientsViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.CommandeClient, v, s, g);
public sealed class FacturesAcompteViewModel(VenteService v, SessionUtilisateur s, GarantieService g) : DocumentsViewModel(TypeDocument.FactureAcompte, v, s, g);

public sealed partial class DocumentAPayer(DocumentResume document) : ObservableObject
{
    public DocumentResume Document { get; } = document;
    [ObservableProperty] private bool _coche;
    [ObservableProperty] private decimal _montant;
}

/// <summary>Règlements clients : encaisser un ou plusieurs documents (partiel ou total), relevé de compte avec ancienneté.</summary>
public sealed partial class ReglementsViewModel : ModuleViewModel, IRecipient<OuvrirReglementsMessage>
{
    private readonly ReglementService _reglements;
    private readonly ClientService _clients;

    public ReglementsViewModel(ReglementService reglements, ClientService clients)
    {
        _reglements = reglements;
        _clients = clients;
        SelecteurClient = new SelecteurClient(clients);
        SelecteurClient.Choisi += c => _ = ExecuterAsync(() => ChoisirClientAsync(c.Id));
        WeakReferenceMessenger.Default.Register(this);
    }

    public SelecteurClient SelecteurClient { get; }
    public IReadOnlyList<Choix<ModePaiement>> Modes => Libelles.ModesPaiement;
    public ObservableCollection<DocumentAPayer> NonPayes { get; } = [];
    public ObservableCollection<LigneReleve> LignesReleve { get; } = [];
    public ObservableCollection<ReglementResume> Recents { get; } = [];

    [ObservableProperty] private ClientResume? _client;
    [ObservableProperty] private Choix<ModePaiement>? _mode;
    [ObservableProperty] private decimal _montant;
    [ObservableProperty] private string? _numeroCheque;
    [ObservableProperty] private string? _banque;
    [ObservableProperty] private DateTime? _echeance;
    [ObservableProperty] private DateTime? _du = new DateTime(DateTime.Today.Year, 1, 1);
    [ObservableProperty] private DateTime? _au = DateTime.Today;
    [ObservableProperty] private Releve? _releve;

    public override async Task ChargerAsync()
    {
        Mode = Modes[0];
        await ChargerRecentsAsync();
    }

    public void Receive(OuvrirReglementsMessage message) => _ = ExecuterAsync(() => ChoisirClientAsync(message.ClientId));

    private async Task ChoisirClientAsync(int clientId)
    {
        Client = await _clients.ResumeAsync(clientId);
        NonPayes.Clear();
        if (Client is null) return;
        foreach (var d in await _reglements.DocumentsNonPayesAsync(clientId))
        {
            var ligne = new DocumentAPayer(d) { Montant = d.Reste };
            ligne.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(DocumentAPayer.Coche)) MettreAJourMontant(); };
            NonPayes.Add(ligne);
        }
        Montant = 0;
        await ChargerReleveAsync();
    }

    private void MettreAJourMontant() => Montant = NonPayes.Where(n => n.Coche).Sum(n => n.Montant);

    [RelayCommand]
    private void ToutCocher()
    {
        foreach (var n in NonPayes) n.Coche = true;
        MettreAJourMontant();
    }

    [RelayCommand]
    private Task Encaisser() => ExecuterAsync(async () =>
    {
        if (Client is null || Mode is null)
        {
            Erreur("Choisissez d'abord le client.");
            return;
        }
        var coches = NonPayes.Where(n => n.Coche && n.Montant > 0).Select(n => (n.Document.Id, n.Montant)).ToList();
        var resultat = await _reglements.EncaisserAsync(Client.Id,
            new PaiementSaisie(Mode.Valeur, Montant, NumeroCheque, Banque, Echeance?.ToUniversalTime()),
            coches.Count > 0 ? coches : null);
        if (!Verifier(resultat, $"Règlement de {Montant:#,0.00} DA enregistré" + (coches.Count == 0 ? " (réparti sur les documents les plus anciens)." : ".")))
            return;
        NumeroCheque = Banque = null;
        Echeance = null;
        var clientId = Client.Id;
        await ChoisirClientAsync(clientId);
        await ChargerRecentsAsync();
        if (Recents.FirstOrDefault(r => r.Id == resultat.Valeur) is { } recu && Dialogues.Confirmer($"Imprimer le reçu {recu.Numero} ?"))
            ImpressionDocuments.ApercuRecu(recu, Client?.Solde ?? 0);
    });

    [RelayCommand]
    private Task AfficherReleve() => ExecuterAsync(ChargerReleveAsync);

    [RelayCommand]
    private void ImprimerReleve()
    {
        if (Releve is { } r) WeakReferenceMessenger.Default.Send(new ImprimerReleveMessage(r));
    }

    private async Task ChargerReleveAsync()
    {
        if (Client is null) return;
        Releve = await _reglements.ReleveAsync(Client.Id, Du?.Date.ToUniversalTime(), Au?.Date.AddDays(1).ToUniversalTime());
        LignesReleve.Clear();
        if (Releve is null) return;
        foreach (var l in Releve.Lignes) LignesReleve.Add(l);
    }

    private async Task ChargerRecentsAsync()
    {
        Recents.Clear();
        foreach (var r in await _reglements.ListerAsync(null, DateTime.Today.AddDays(-7).ToUniversalTime(), null, 200)) Recents.Add(r);
    }
}

/// <summary>Caisse : ouverture avec fond, clôture avec comptage et rapport Z, historique des journées.</summary>
public sealed partial class CaisseViewModel(CaisseService caisse) : ModuleViewModel
{
    public ObservableCollection<SessionCaisseResume> Sessions { get; } = [];

    [ObservableProperty] private SessionCaisseResume? _ouverte;
    [ObservableProperty] private RapportZ? _rapportEnCours;
    [ObservableProperty] private decimal _fond;
    [ObservableProperty] private decimal _compte;
    [ObservableProperty] private string? _noteCloture;
    [ObservableProperty] private SessionCaisseResume? _selection;
    [ObservableProperty] private RapportZ? _rapport;

    public bool EstOuverte => Ouverte is not null;

    partial void OnOuverteChanged(SessionCaisseResume? value) => OnPropertyChanged(nameof(EstOuverte));

    partial void OnSelectionChanged(SessionCaisseResume? value) =>
        _ = ExecuterAsync(async () => Rapport = value is null ? null : await caisse.RapportAsync(value.Id));

    public override Task ChargerAsync() => RafraichirAsync();

    [RelayCommand]
    private Task Ouvrir() => ExecuterAsync(async () =>
    {
        if (Verifier(await caisse.OuvrirAsync(Fond), "Caisse ouverte.")) await RafraichirAsync();
    });

    [RelayCommand]
    private Task Cloturer() => ExecuterAsync(async () =>
    {
        if (RapportEnCours is { } r && !Dialogues.Confirmer($"Clôturer la caisse ? Attendu {r.Attendu:#,0.00} DA, compté {Compte:#,0.00} DA, écart {Compte - r.Attendu:#,0.00} DA.")) return;
        var resultat = await caisse.CloturerAsync(Compte, NoteCloture);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        Succes($"Caisse clôturée : rapport {resultat.Valeur!.Session.NumeroZ}.");
        NoteCloture = null;
        Compte = 0;
        await RafraichirAsync();
        ImpressionDocuments.ApercuRapportZ(resultat.Valeur);
    });

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(RafraichirAsync);

    [RelayCommand]
    private void ImprimerZ()
    {
        if (Rapport is { } r) ImpressionDocuments.ApercuRapportZ(r);
    }

    private async Task RafraichirAsync()
    {
        Ouverte = await caisse.SessionOuverteAsync();
        RapportEnCours = Ouverte is null ? null : await caisse.RapportAsync(Ouverte.Id);
        Sessions.Clear();
        foreach (var s in await caisse.ListerSessionsAsync()) Sessions.Add(s);
    }
}

/// <summary>Dépenses du magasin (loyer, électricité, transport…).</summary>
public sealed partial class DepensesViewModel(CaisseService caisse) : ModuleViewModel
{
    public IReadOnlyList<string> Categories => Libelles.CategoriesDepense;
    public IReadOnlyList<Choix<ModePaiement>> Modes => Libelles.ModesPaiement;
    public ObservableCollection<DepenseResume> Liste { get; } = [];

    [ObservableProperty] private string _categorie = "";
    [ObservableProperty] private decimal _montant;
    [ObservableProperty] private Choix<ModePaiement>? _mode;
    [ObservableProperty] private string? _note;
    [ObservableProperty] private DateTime? _du = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
    [ObservableProperty] private DateTime? _au = DateTime.Today;
    [ObservableProperty] private string _total = "";

    public override async Task ChargerAsync()
    {
        Mode = Modes[0];
        Categorie = Categories[0];
        await RechercherAsync();
    }

    [RelayCommand]
    private Task Saisir() => ExecuterAsync(async () =>
    {
        if (Mode is null) return;
        if (!Verifier(await caisse.SaisirDepenseAsync(Categorie, Montant, Mode.Valeur, Note), "Dépense enregistrée.")) return;
        Montant = 0;
        Note = null;
        await RechercherAsync();
    });

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(RechercherAsync);

    private async Task RechercherAsync()
    {
        var liste = await caisse.ListerDepensesAsync(Du?.Date.ToUniversalTime(), Au?.Date.AddDays(1).ToUniversalTime());
        Liste.Clear();
        foreach (var d in liste) Liste.Add(d);
        Total = $"{liste.Count} dépense(s) · total {liste.Sum(d => d.Montant):#,0.00} DA";
    }
}

/// <summary>Consignes ouvertes (pièces en échange standard dont l'ancienne pièce n'est pas revenue) et leur retour.</summary>
public sealed partial class ConsignesViewModel(VenteService ventes, SessionUtilisateur session) : ModuleViewModel
{
    public bool PeutRembourser { get; } = session.Peut(Permissions.RembourserEspeces);
    public ObservableCollection<ConsigneResume> Liste { get; } = [];

    [ObservableProperty] private bool _ouvertesSeulement = true;
    [ObservableProperty] private ConsigneResume? _selection;
    [ObservableProperty] private decimal _montantRendu;
    [ObservableProperty] private string? _etatPiece = "bon";
    [ObservableProperty] private bool _rembourserEspeces;

    public override Task ChargerAsync() => RechercherAsync();

    partial void OnOuvertesSeulementChanged(bool value) => _ = ExecuterAsync(RechercherAsync);

    partial void OnSelectionChanged(ConsigneResume? value)
    {
        if (value is not null) MontantRendu = value.Montant;
    }

    [RelayCommand]
    private Task Retourner() => ExecuterAsync(async () =>
    {
        if (Selection is not { } c) return;
        var question = MontantRendu > 0
            ? $"Rendre {MontantRendu:#,0.00} DA sur la consigne de {c.ArticleCode} ({c.ClientNom}) " + (RembourserEspeces ? "en espèces ?" : "au crédit du client ?")
            : $"Ancienne pièce refusée : la consigne de {c.ArticleCode} ({c.ClientNom}) est perdue. Continuer ?";
        if (!Dialogues.Confirmer(question)) return;
        var resultat = await ventes.RetournerConsigneAsync(c.Id, MontantRendu, RembourserEspeces, EtatPiece);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        Succes("Retour de consigne enregistré. L'ancienne pièce va en zone Consignes (CON).");
        if (resultat.Valeur is { } id)
        {
            WeakReferenceMessenger.Default.Send(new DocumentValideMessage(id, TypeDocument.RetourConsigne));
            if (Dialogues.Confirmer("Imprimer le bon de retour de consigne ?")) WeakReferenceMessenger.Default.Send(new ImprimerDocumentMessage(id));
        }
        await RechercherAsync();
    });

    private async Task RechercherAsync()
    {
        Liste.Clear();
        foreach (var c in await ventes.ListerConsignesAsync(null, OuvertesSeulement)) Liste.Add(c);
        Selection = Liste.FirstOrDefault();
    }
}
