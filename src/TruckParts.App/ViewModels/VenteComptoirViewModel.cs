using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.App.ViewModels;

/// <summary>Ouvre la vente au comptoir avec une saisie préparée (conversion d'un devis, reprise d'une vente en attente…).</summary>
public sealed record ChargerVenteMessage(DocumentSaisie Saisie, string Origine);

/// <summary>Ajoute une pièce à la vente en cours (ex. depuis la palette Ctrl+K).</summary>
public sealed record AjouterArticleVenteMessage(int ArticleId);

/// <summary>Un document vient d'être validé : les listes se mettent à jour, l'impression peut partir.</summary>
public sealed record DocumentValideMessage(int DocumentId, TypeDocument Type, bool DepuisComptoir = false);

/// <summary>Choix d'un client dans une liste qui se filtre pendant la frappe (nom, téléphone, immatriculation, code).</summary>
public sealed partial class SelecteurClient : ObservableObject
{
    private readonly ClientService _clients;
    private readonly DispatcherTimer _minuterie = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public SelecteurClient(ClientService clients)
    {
        _clients = clients;
        _minuterie.Tick += async (_, _) =>
        {
            _minuterie.Stop();
            await ChargerAsync(Texte, 30, Texte.Length > 0);
        };
    }

    private async Task ChargerAsync(string texte, int maximum, bool afficher)
    {
        try
        {
            var liste = await _clients.RechercherAsync(new FiltreClients(texte, Maximum: maximum));
            Resultats.Clear();
            foreach (var c in liste) Resultats.Add(c);
            Selection = Resultats.FirstOrDefault();
            EnRecherche = afficher;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
    }

    /// <summary>Toute la liste des clients (par nom), pour en choisir un sans rien taper.</summary>
    [RelayCommand]
    private Task MontrerTous()
    {
        _minuterie.Stop();
        return ChargerAsync(Texte, 500, true);
    }

    public ObservableCollection<ClientResume> Resultats { get; } = [];

    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private bool _enRecherche;
    [ObservableProperty] private ClientResume? _selection;

    public event Action<ClientResume>? Choisi;

    partial void OnTexteChanged(string value)
    {
        _minuterie.Stop();
        if (string.IsNullOrWhiteSpace(value))
        {
            EnRecherche = false;
            return;
        }
        _minuterie.Start();
    }

    /// <summary>Entrée : le client choisi ; liste pas encore là → recherche tout de suite ; case vide → liste complète.</summary>
    [RelayCommand]
    private async Task Choisir(ClientResume? client)
    {
        if (client is null && !EnRecherche)
        {
            _minuterie.Stop();
            if (string.IsNullOrWhiteSpace(Texte))
            {
                await ChargerAsync("", 500, true);
                return;
            }
            await ChargerAsync(Texte, 30, false);
        }
        client ??= Selection;
        if (client is null)
        {
            EnRecherche = true;
            return;
        }
        EnRecherche = false;
        Texte = "";
        Choisi?.Invoke(client);
    }

    [RelayCommand]
    private void Fermer()
    {
        EnRecherche = false;
        Texte = "";
    }
}

/// <summary>Une ligne de la vente en cours.</summary>
public sealed partial class LigneVente : ObservableObject
{
    public LigneVente(LigneProposee a, decimal quantite)
    {
        ArticleId = a.ArticleId;
        Code = a.Code;
        Designation = a.Designation;
        Reference = a.Reference;
        Emplacement = a.Emplacement;
        StockAvant = a.Stock;
        Cout = a.Cout;
        ConsigneUnitaire = a.ConsigneUnitaire;
        _quantite = quantite;
        _prixUnitaire = a.PrixUnitaire;
        _remisePct = 0; // remise à 0 % : le vendeur la saisit sur la ligne ou sur le total
    }

    public int ArticleId { get; }
    public string Code { get; }
    public string Designation { get; }
    public string? Reference { get; }
    public string? Emplacement { get; }
    public decimal StockAvant { get; }
    public decimal Cout { get; }

    /// <summary>Prix d'achat affiché à côté du prix de vente (« — » tant que la pièce n'a pas été achetée).</summary>
    public string CoutTexte => Cout > 0 ? NombreFrancais.Ecrire(Cout, true) : "—";
    public decimal ConsigneUnitaire { get; }
    public bool AConsigne => ConsigneUnitaire > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total), nameof(StockApres), nameof(ConsigneTotal), nameof(SousCout))]
    private decimal _quantite;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total), nameof(SousCout))]
    private decimal _prixUnitaire;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total), nameof(SousCout))]
    private decimal _remisePct;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConsigneTotal))]
    private bool _anciennePieceRendue;

    public decimal Total => Math.Round(Quantite * PrixUnitaire * (1 - RemisePct / 100m), 2, MidpointRounding.AwayFromZero);
    public decimal ConsigneTotal => AnciennePieceRendue ? 0 : Math.Round(Quantite * ConsigneUnitaire, 2, MidpointRounding.AwayFromZero);
    public decimal StockApres => StockAvant - Quantite;
    public bool SousCout => Cout > 0 && Quantite > 0 && Total / Quantite < Cout;

    /// <summary>Remise de la ligne combinée avec la remise sur le total (5 % puis 10 % → 14,5 %), au centième.</summary>
    public decimal RemiseAvec(decimal remiseTotale) => Math.Round(100 - (100 - RemisePct) * (100 - remiseTotale) / 100, 2, MidpointRounding.AwayFromZero);

    // Même calcul que le service (quantité × prix − remise, au centime près).
    public decimal TotalAvec(decimal remiseTotale) =>
        Math.Round(Quantite * PrixUnitaire * (1 - RemiseAvec(remiseTotale) / 100m), 2, MidpointRounding.AwayFromZero);

    /// <summary>La ligne enregistrée porte la remise combinée : les marges et rapports restent justes.</summary>
    public LigneSaisie VersSaisie(decimal remiseTotale = 0) =>
        new(ArticleId, Quantite, PrixUnitaire, RemiseAvec(remiseTotale), AnciennePieceRendue: AnciennePieceRendue);
}

/// <summary>
/// Vente au comptoir (F2, docs/03 M4) : client, recherche toujours prête (scan → Entrée ajoute la ligne),
/// lignes modifiables, totaux, encaissement (F9) en espèces / chèque / virement / carte / à crédit, mise en attente (F8).
/// Sert aussi à faire un devis, une proforma, un BL ou une facture.
/// </summary>
public sealed partial class VenteComptoirViewModel : ModuleViewModel, IRecipient<ChargerVenteMessage>, IRecipient<AjouterArticleVenteMessage>
{
    private readonly VenteService _ventes;
    private readonly ArticleService _articles;
    private readonly ClientService _clients;
    private readonly CaisseService _caisse;
    private int? _brouillonId;
    private int? _origineId;
    private int? _rectifieId;
    private bool _saisieChargee;
    // Quantité de l'article choisi : demandée avant l'ajout (case « Quantité »), pré-remplie par « 3*F1 ».
    [ObservableProperty] private decimal _quantiteChoisie = 1;
    // Recherche pendant la frappe : lancée après une courte pause, une réponse dépassée est ignorée.
    private readonly DispatcherTimer _minuterieRecherche = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private int _numeroRecherche;
    private readonly TaskCompletionSource _pret = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public VenteComptoirViewModel(VenteService ventes, ArticleService articles, ClientService clients, CaisseService caisse, StockService stock,
        SessionUtilisateur session)
    {
        _stock = stock;
        PeutCorrigerStock = session.Peut(Permissions.StockAjuster);
        _ventes = ventes;
        _articles = articles;
        _clients = clients;
        _caisse = caisse;
        PeutVendreSousCout = session.Peut(Permissions.VendreSousCout);
        PeutVoirAchats = session.Peut(Permissions.PrixAchatVoir);
        _modePaiement = ModesPaiement[0];
        _typeVente = TypeParDefaut;
        _minuterieRecherche.Tick += async (_, _) =>
        {
            _minuterieRecherche.Stop();
            await ExecuterAsync(() => ChercherAsync(false));
        };
        SelecteurClient = new SelecteurClient(clients);
        SelecteurClient.Choisi += c => _ = ExecuterAsync(() => DefinirClientAsync(c));
        Lignes.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (LigneVente l in e.NewItems) l.PropertyChanged += (_, _) => RecalculerTotaux();
            RecalculerTotaux();
        };
        WeakReferenceMessenger.Default.Register<ChargerVenteMessage>(this);
        WeakReferenceMessenger.Default.Register<AjouterArticleVenteMessage>(this);
    }

    public SelecteurClient SelecteurClient { get; }
    public bool PeutVendreSousCout { get; }

    public IReadOnlyList<Choix<TypeDocument>> TypesVente { get; } =
    [
        new(TypeDocument.BonLivraison, Traduction.T("Bon de livraison")),
        new(TypeDocument.Facture, Traduction.T("Facture")),
        new(TypeDocument.Devis, Traduction.T("Devis")),
        new(TypeDocument.Proforma, Traduction.T("Proforma")),
        new(TypeDocument.CommandeClient, Traduction.T("Bon de commande client")),
    ];

    /// <summary>Document proposé à chaque nouvelle vente : la facture (le ticket reste au choix).</summary>
    private Choix<TypeDocument> TypeParDefaut => TypesVente.First(t => t.Valeur == TypeDocument.Facture);

    public ObservableCollection<LigneVente> Lignes { get; } = [];
    public ObservableCollection<ArticleResultat> ResultatsArticles { get; } = [];
    public ObservableCollection<VehiculeChoix> Vehicules { get; } = [];
    public ObservableCollection<DocumentResume> EnAttente { get; } = [];

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(EstOffre), nameof(TitreBoutonValider))] private Choix<TypeDocument> _typeVente;
    [ObservableProperty] private ClientResume? _client;
    [ObservableProperty] private VehiculeChoix? _vehicule;
    [ObservableProperty] private bool _compatiblesSeulement;
    [ObservableProperty] private bool _blChiffre = true;
    [ObservableProperty] private string? _note;
    [ObservableProperty] private string _recherche = "";
    [ObservableProperty] private ArticleResultat? _resultatSelection;
    [ObservableProperty] private bool _resultatsVisibles;
    [ObservableProperty] private LigneVente? _ligneSelection;
    [ObservableProperty] private string _origine = "";

    /// <summary>Remise sur le total de la facture, en %, en plus de la remise de chaque ligne.</summary>
    [ObservableProperty] private decimal _remiseTotalePct;

    partial void OnRemiseTotalePctChanged(decimal value)
    {
        if (value is < 0 or > 100)
        {
            RemiseTotalePct = Math.Clamp(value, 0, 100);
            return;
        }
        RecalculerTotaux();
    }

    [ObservableProperty] private decimal _totalBrut;
    [ObservableProperty] private decimal _totalRemise;
    [ObservableProperty] private decimal _totalConsigne;
    [ObservableProperty] private decimal _netAPayer;
    [ObservableProperty] private bool _alerteSousCout;

    [ObservableProperty] private bool _caisseOuverte;
    [ObservableProperty] private decimal _fondCaisse;

    // Encaissement (F9)
    // Paiement, choisi sur l'écran sous les lignes : « Encaisser (F9) » valide tout de suite, sans autre fenêtre.
    public IReadOnlyList<Choix<string>> ModesPaiement { get; } =
    [
        new("Especes", Traduction.T("Espèces")), new("Cheque", Traduction.T("Chèque")), new("Carte", Traduction.T("Carte")),
        new("Virement", Traduction.T("Virement")), new("Credit", Traduction.T("À crédit")),
    ];
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(EstEspeces), nameof(EstCheque), nameof(Rendu), nameof(RenduVisible))] private Choix<string> _modePaiement = null!;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Rendu), nameof(RenduVisible))] private decimal? _especesDonnees;
    [ObservableProperty] private string? _numeroCheque;
    [ObservableProperty] private string? _banque;
    [ObservableProperty] private DateTime? _echeanceCheque;
    public bool EstEspeces => ModePaiement?.Valeur == "Especes";
    public bool EstCheque => ModePaiement?.Valeur == "Cheque";

    // Article choisi dans les résultats : sa quantité puis son prix, avec son stock et son prix d'achat sous les yeux.
    [ObservableProperty] private decimal _prixChoisi;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CoutChoisi), nameof(CoutChoisiTexte), nameof(PrixSousCout))] private LigneProposee? _apercuChoisi;
    public bool PeutVoirAchats { get; }
    public decimal? CoutChoisi => ApercuChoisi is { Cout: > 0 } a ? a.Cout : null;
    public string CoutChoisiTexte => CoutChoisi is { } c ? $"{NombreFrancais.Ecrire(c, true)} DA" : "—";
    public bool PrixSousCout => CoutChoisi is { } c && PrixChoisi < c;
    partial void OnPrixChoisiChanged(decimal value) => OnPropertyChanged(nameof(PrixSousCout));

    public bool EstOffre => TypesDocument.EstOffre(TypeVente.Valeur);
    public string TitreBoutonValider => EstOffre
        ? Traduction.EstArabe ? $"تأكيد {TypeVente.Libelle}" : $"Valider le {TypeVente.Libelle.ToLowerInvariant()}"
        : Traduction.T("Encaisser (F9)");
    public decimal Rendu => EstEspeces && EspecesDonnees is { } donnees && donnees > NetAPayer ? donnees - NetAPayer : 0;
    public bool RenduVisible => Rendu > 0;
    public string ClientInfo => Client is null ? "" :
        Client.EstComptoir ? Traduction.T("Vente au comptant") :
        $"{Client.TypeLibelle} · {Client.NiveauLibelle}{(Client.RemisePct > 0 ? $" − {Client.RemisePct:0.##} %" : "")} · solde {Client.Solde:#,0.00} DA" +
        (Client.PlafondCredit > 0 ? $" / plafond {Client.PlafondCredit:#,0.00} DA" : " · pas de crédit") + (Client.Bloque ? " · BLOQUÉ" : "");

    /// <summary>Demande à la vue de remettre le curseur dans la recherche d'articles.</summary>
    public event EventHandler? FocusRecherche;

    /// <summary>Demande à la vue de mettre le curseur dans la case « Quantité » de l'article choisi.</summary>
    public event EventHandler? FocusQuantite;

    /// <summary>Demande à la vue de mettre le curseur dans la case « Prix » de l'article choisi (après la quantité).</summary>
    public event EventHandler? FocusPrix;

    /// <summary>Entrée dans la quantité : on passe au prix (modifiable avant l'ajout).</summary>
    [RelayCommand]
    private void ValiderQuantite()
    {
        if (QuantiteChoisie <= 0)
        {
            Erreur("Indiquez une quantité plus grande que zéro.");
            return;
        }
        Message = null;
        FocusPrix?.Invoke(this, EventArgs.Empty);
    }

    // L'article choisi change : on affiche son stock, son prix d'achat et le prix pour ce client (proposé dans « Prix »).
    partial void OnResultatSelectionChanged(ArticleResultat? value) => _ = ChargerApercuAsync(value);

    private async Task ChargerApercuAsync(ArticleResultat? article)
    {
        ApercuChoisi = null;
        if (article is null) return;
        PrixChoisi = article.PrixDetail;
        try
        {
            var client = Client ?? await _clients.ComptoirAsync();
            var apercu = await _ventes.PreparerLigneAsync(article.Id, client.Id);
            if (!ReferenceEquals(ResultatSelection, article) || apercu is null) return;
            ApercuChoisi = apercu;
            PrixChoisi = apercu.PrixUnitaire;
        }
        catch (Exception ex)
        {
            // Un aperçu qui échoue n'empêche pas la vente : le prix détail reste proposé.
            JournalErreurs.Ecrire(ex);
        }
    }

    public override async Task ChargerAsync()
    {
        try
        {
            if (!_saisieChargee) await NouvelleVenteAsync();
            await RafraichirCaisseAsync();
            await RafraichirEnAttenteAsync();
        }
        finally
        {
            _pret.TrySetResult();
        }
    }

    /// <summary>Une pièce choisie ailleurs : ajoutée une fois la vente prête (l'onglet vient peut-être de s'ouvrir).</summary>
    public void Receive(AjouterArticleVenteMessage message) => _ = ExecuterAsync(async () =>
    {
        await _pret.Task;
        await AjouterArticleAsync(message.ArticleId);
    });

    public void Receive(ChargerVenteMessage message) => _ = ExecuterAsync(() => ChargerSaisieAsync(message.Saisie, message.Origine));

    partial void OnClientChanged(ClientResume? value) => OnPropertyChanged(nameof(ClientInfo));

    // Un nouveau texte efface le choix en cours (Entrée ne peut pas ajouter l'article d'une recherche précédente) et relance
    // la recherche pendant la frappe.
    partial void OnRechercheChanged(string value)
    {
        ResultatsVisibles = false;
        _minuterieRecherche.Stop();
        if (value.Trim().Length >= 2) _minuterieRecherche.Start();
    }


    // ---------- Client ----------

    private async Task DefinirClientAsync(ClientResume client)
    {
        var precedent = Client;
        Client = await _clients.ResumeAsync(client.Id) ?? client;
        Vehicules.Clear();
        foreach (var v in await _clients.VehiculesAsync(client.Id)) Vehicules.Add(v);
        Vehicule = null;
        CompatiblesSeulement = false;
        // Changer de client recalcule les prix (niveau de prix et remise du nouveau client).
        if (precedent is not null && precedent.Id != Client.Id && Lignes.Count > 0)
        {
            var anciennes = Lignes.ToList();
            Lignes.Clear();
            foreach (var l in anciennes)
                if (await _ventes.PreparerLigneAsync(l.ArticleId, Client.Id) is { } p)
                    Lignes.Add(new LigneVente(p, l.Quantite) { AnciennePieceRendue = l.AnciennePieceRendue });
            Succes("Prix recalculés pour ce client.");
        }
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private Task ClientComptoir() => ExecuterAsync(async () => await DefinirClientAsync(await _clients.ComptoirAsync()));

    // ---------- Articles ----------

    /// <summary>
    /// Entrée dans la recherche : si les articles trouvés sont affichés (pendant la frappe ou après un premier Entrée),
    /// le curseur passe à la quantité de l'article choisi ; sinon la recherche part tout de suite et le plus proche est choisi.
    /// </summary>
    [RelayCommand]
    private Task ValiderRecherche() => ExecuterAsync(async () =>
    {
        if (ResultatsVisibles && ResultatSelection is not null)
        {
            FocusQuantite?.Invoke(this, EventArgs.Empty);
            return;
        }
        _minuterieRecherche.Stop();
        await ChercherAsync(true);
    });

    /// <summary>
    /// Cherche le texte tapé et affiche les articles, le plus proche choisi (correspondance exacte d'abord, ex. un scan).
    /// « Aucun article » n'est signalé qu'après Entrée, pas pendant la frappe.
    /// </summary>
    private async Task ChercherAsync(bool apresEntree)
    {
        if (string.IsNullOrWhiteSpace(Recherche)) return;
        var tape = Recherche;
        var numero = ++_numeroRecherche;
        var texte = tape.Trim();
        // « 3*F1 » : quantité avant le code.
        var quantite = 1m;
        var etoile = texte.IndexOf('*');
        if (etoile > 0 && decimal.TryParse(texte[..etoile].Trim(), out var q) && q > 0)
        {
            quantite = q;
            texte = texte[(etoile + 1)..].Trim();
        }
        var resultats = await _articles.RechercherAsync(new FiltreArticles(texte,
            ModeleVehiculeId: CompatiblesSeulement ? Vehicule?.ModeleVehiculeId : null, Maximum: 50));
        if (numero != _numeroRecherche || Recherche != tape) return; // le texte a changé entre-temps
        if (resultats.Count == 0)
        {
            if (apresEntree) Erreur($"Aucun article ne correspond à « {texte} ».");
            return;
        }
        var cle = Normalisation.Reference(texte);
        var exact = resultats.FirstOrDefault(r => Normalisation.Reference(r.Code) == cle || r.CodeBarres == texte
            || r.RefOE is { } oe && Normalisation.Reference(oe) == cle);
        ResultatsArticles.Clear();
        foreach (var r in resultats) ResultatsArticles.Add(r);
        ResultatSelection = exact ?? ResultatsArticles[0];
        QuantiteChoisie = quantite;
        ResultatsVisibles = true;
        Message = null;
    }

    [RelayCommand]
    private Task AjouterResultat(ArticleResultat? article) => ExecuterAsync(async () =>
    {
        article ??= ResultatSelection;
        if (article is null) return;
        if (QuantiteChoisie <= 0)
        {
            Erreur("Indiquez une quantité plus grande que zéro.");
            FocusQuantite?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (PrixChoisi < 0)
        {
            Erreur("Le prix ne peut pas être négatif.");
            FocusPrix?.Invoke(this, EventArgs.Empty);
            return;
        }
        await AjouterArticleAsync(article.Id, QuantiteChoisie, PrixChoisi);
    });

    /// <summary>Entrée sur un article des résultats : on passe à sa quantité.</summary>
    public void DemanderQuantite()
    {
        if (ResultatsVisibles && ResultatSelection is not null) FocusQuantite?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>↑ ↓ dans la recherche : change l'article choisi sans quitter la case.</summary>
    public void ChoisirResultat(int sens)
    {
        if (!ResultatsVisibles || ResultatsArticles.Count == 0) return;
        var i = ResultatSelection is null ? -1 : ResultatsArticles.IndexOf(ResultatSelection);
        ResultatSelection = ResultatsArticles[Math.Clamp(i + sens, 0, ResultatsArticles.Count - 1)];
    }

    [RelayCommand]
    private void FermerResultats()
    {
        ResultatsVisibles = false;
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    // Stock insuffisant à l'ajout d'une pièce : on corrige le stock ici, sans quitter la vente, puis la pièce est ajoutée.
    private readonly StockService _stock;
    private (int ArticleId, decimal Quantite, decimal? Prix)? _ajoutEnAttente;
    public bool PeutCorrigerStock { get; }
    public event EventHandler? FocusCorrectionStock;
    [ObservableProperty] private bool _correctionStockOuverte;
    [ObservableProperty] private string _correctionTexte = "";
    [ObservableProperty] private decimal _correctionQuantite;
    [ObservableProperty] private string _correctionMotif = "Comptage : pièce trouvée en rayon";

    [RelayCommand]
    private Task CorrigerStockEtAjouter() => ExecuterAsync(async () =>
    {
        if (_ajoutEnAttente is not { } attente) return;
        if (!PeutCorrigerStock)
        {
            Erreur("Vous n'avez pas le droit de corriger le stock : demandez au gérant.");
            return;
        }
        if (string.IsNullOrWhiteSpace(CorrectionMotif))
        {
            Erreur("Indiquez pourquoi le stock change (ex. comptage, erreur de saisie).");
            return;
        }
        var r = await _stock.AjusterAsync(attente.ArticleId, CorrectionQuantite, TypeMouvement.Ajustement, CorrectionMotif.Trim());
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        var nouveau = CorrectionQuantite;
        FermerCorrection();
        await AjouterArticleAsync(attente.ArticleId, attente.Quantite, attente.Prix);
        Succes($"Stock corrigé ({nouveau:0.###} en stock) et pièce ajoutée.");
    });

    [RelayCommand]
    private void AnnulerCorrectionStock()
    {
        FermerCorrection();
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    private void FermerCorrection()
    {
        CorrectionStockOuverte = false;
        _ajoutEnAttente = null;
    }

    private async Task AjouterArticleAsync(int articleId, decimal quantite = 1, decimal? prix = null)
    {
        if (Client is null) await DefinirClientAsync(await _clients.ComptoirAsync());
        var proposee = await _ventes.PreparerLigneAsync(articleId, Client!.Id);
        if (proposee is null) return;
        if (!proposee.Actif)
        {
            Erreur($"L'article {proposee.Code} est désactivé.");
            return;
        }
        // Pas assez en stock pour une vente (pas un devis) : la correction du stock s'ouvre ici, la pièce n'est pas ajoutée avant.
        var besoin = Lignes.Where(l => l.ArticleId == articleId).Sum(l => l.Quantite) + quantite;
        if (!EstOffre && proposee.Stock < besoin)
        {
            _ajoutEnAttente = (articleId, quantite, prix);
            CorrectionTexte = $"Stock insuffisant : {proposee.Code} — {proposee.Designation}. En stock : {proposee.Stock:0.###}, il en faut {besoin:0.###}. "
                + "Si la pièce est bien là, corrigez le stock pour l'ajouter à la facture.";
            CorrectionQuantite = besoin;
            CorrectionStockOuverte = true;
            Recherche = "";
            ResultatsVisibles = false;
            QuantiteChoisie = 1;
            Message = null;
            FocusCorrectionStock?.Invoke(this, EventArgs.Empty);
            return;
        }
        // Le même article une 2e fois : on augmente la quantité.
        if (Lignes.FirstOrDefault(l => l.ArticleId == articleId) is { } existante) existante.Quantite += quantite;
        else Lignes.Add(new LigneVente(proposee, quantite));
        LigneSelection = Lignes.First(l => l.ArticleId == articleId);
        if (prix is { } p) LigneSelection.PrixUnitaire = p;
        Recherche = "";
        ResultatsVisibles = false;
        QuantiteChoisie = 1;
        Message = null;
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void RetirerLigne(LigneVente? ligne)
    {
        ligne ??= LigneSelection;
        if (ligne is not null) Lignes.Remove(ligne);
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    private void RecalculerTotaux()
    {
        TotalBrut = Lignes.Sum(l => Math.Round(l.Quantite * l.PrixUnitaire, 2, MidpointRounding.AwayFromZero));
        var lignes = Lignes.Sum(l => l.TotalAvec(RemiseTotalePct));
        TotalRemise = TotalBrut - lignes;
        TotalConsigne = Lignes.Sum(l => l.ConsigneTotal);
        NetAPayer = lignes + TotalConsigne;
        AlerteSousCout = Lignes.Any(l => l.SousCout);
        OnPropertyChanged(nameof(Rendu));
        OnPropertyChanged(nameof(RenduVisible));
    }

    // ---------- Encaissement et validation ----------

    [RelayCommand]
    private Task Encaisser() => ExecuterAsync(async () =>
    {
        if (Lignes.Count == 0)
        {
            Erreur("Ajoutez au moins un article.");
            return;
        }
        if (EstOffre)
        {
            await ValiderAsync([]);
            return;
        }
        if (EstEspeces && EspecesDonnees is > 0 && EspecesDonnees < NetAPayer)
        {
            Erreur("Les espèces données sont inférieures au net à payer.");
            return;
        }
        // Tout le net à payer dans le mode choisi ; « À crédit » : rien n'est encaissé, le montant va au compte du client.
        var montant = NetAPayer;
        IReadOnlyList<PaiementSaisie> paiements = ModePaiement.Valeur switch
        {
            "Especes" => [new(TruckParts.Domain.Entities.ModePaiement.Especes, montant)],
            "Cheque" => [new(TruckParts.Domain.Entities.ModePaiement.Cheque, montant, NumeroCheque, Banque, EcheanceCheque?.ToUniversalTime())],
            "Carte" => [new(TruckParts.Domain.Entities.ModePaiement.Carte, montant)],
            "Virement" => [new(TruckParts.Domain.Entities.ModePaiement.Virement, montant)],
            _ => [],
        };
        await ValiderAsync(paiements);
    });

    private async Task ValiderAsync(IReadOnlyList<PaiementSaisie> paiements)
    {
        if (AlerteSousCout && !PeutVendreSousCout)
        {
            Erreur("Un prix est en dessous du prix de revient (ligne en rouge). Un gérant doit valider cette vente.");
            return;
        }
        var type = TypeVente.Valeur;
        var resultat = await _ventes.ValiderAsync(Saisie(), paiements);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        var detail = await _ventes.LireAsync(resultat.Valeur);
        var rendu = Rendu;
        EspecesDonnees = null;
        NumeroCheque = Banque = null;
        EcheanceCheque = null;
        ModePaiement = ModesPaiement[0];
        WeakReferenceMessenger.Default.Send(new DocumentValideMessage(resultat.Valeur, type, DepuisComptoir: true));
        await NouvelleVenteAsync(garderType: true);
        Succes($"{detail?.TypeLibelle} {detail?.Numero} validé — {detail?.NetAPayer:#,0.00} DA." + (rendu > 0 ? $"  Monnaie à rendre : {rendu:#,0.00} DA." : ""));
        await RafraichirEnAttenteAsync();
    }

    // ---------- En attente, nouvelle vente ----------

    [RelayCommand]
    private Task MettreEnAttente() => ExecuterAsync(async () =>
    {
        if (Lignes.Count == 0) return;
        var resultat = await _ventes.EnregistrerBrouillonAsync(Saisie(), enAttente: true);
        if (!Verifier(resultat, "Vente mise en attente. Reprenez-la dans la liste « En attente ».")) return;
        await NouvelleVenteAsync(garderType: true);
        Succes("Vente mise en attente. Reprenez-la dans la liste « En attente ».");
        await RafraichirEnAttenteAsync();
    });

    [RelayCommand]
    private Task Reprendre(DocumentResume? document) => ExecuterAsync(async () =>
    {
        if (document is null) return;
        if (Lignes.Count > 0 && !Dialogues.Confirmer("Abandonner la vente en cours pour reprendre celle-ci ?")) return;
        var saisie = await _ventes.ReprendreAsync(document.Id);
        if (saisie is null)
        {
            Erreur("Cette vente n'est plus en attente (reprise par un collègue ?).");
            await RafraichirEnAttenteAsync();
            return;
        }
        await ChargerSaisieAsync(saisie, $"Vente en attente du {DateUtcVersLocale.Formater(document.CreeLeUtc)}");
    });

    [RelayCommand]
    private Task SupprimerEnAttente(DocumentResume? document) => ExecuterAsync(async () =>
    {
        if (document is null || !Dialogues.Confirmer($"Supprimer la vente en attente de {document.ClientNom} ?")) return;
        if (Verifier(await _ventes.SupprimerBrouillonAsync(document.Id), "Vente en attente supprimée.")) await RafraichirEnAttenteAsync();
    });

    [RelayCommand]
    private Task NouvelleVente() => ExecuterAsync(async () =>
    {
        if (Lignes.Count > 0 && !Dialogues.Confirmer("Abandonner la vente en cours ?")) return;
        await NouvelleVenteAsync();
        Message = null;
    });

    private async Task NouvelleVenteAsync(bool garderType = false)
    {
        _brouillonId = null;
        _origineId = null;
        _rectifieId = null;
        _saisieChargee = false;
        Origine = "";
        Lignes.Clear();
        Note = null;
        RemiseTotalePct = 0;
        BlChiffre = true;
        ResultatsVisibles = false;
        Recherche = "";
        if (!garderType || TypeVente is null) TypeVente = TypeParDefaut;
        await DefinirClientAsync(await _clients.ComptoirAsync());
    }

    private async Task ChargerSaisieAsync(DocumentSaisie saisie, string origine)
    {
        _saisieChargee = true;
        Lignes.Clear();
        _brouillonId = saisie.Id;
        _origineId = saisie.OrigineId;
        _rectifieId = saisie.RectifieId;
        TypeVente = TypesVente.FirstOrDefault(t => t.Valeur == saisie.Type) ?? TypeParDefaut;
        var client = await _clients.ResumeAsync(saisie.ClientId);
        if (client is not null)
        {
            Client = null; // pas de recalcul des prix : ceux de la saisie sont gardés
            await DefinirClientAsync(client);
        }
        Vehicule = Vehicules.FirstOrDefault(v => v.Id == saisie.VehiculeClientId);
        BlChiffre = saisie.Chiffre;
        Note = saisie.Note;
        foreach (var l in saisie.Lignes.Where(l => l.ArticleId is not null))
        {
            if (await _ventes.PreparerLigneAsync(l.ArticleId!.Value, saisie.ClientId) is not { } p) continue;
            Lignes.Add(new LigneVente(p, l.Quantite)
            {
                PrixUnitaire = l.PrixUnitaire ?? p.PrixUnitaire,
                RemisePct = l.RemisePct ?? p.RemisePct,
                AnciennePieceRendue = l.AnciennePieceRendue,
            });
        }
        Origine = origine;
        Succes($"{origine} chargé : vérifiez puis validez.");
    }

    private DocumentSaisie Saisie() => new()
    {
        Id = _brouillonId,
        Type = TypeVente.Valeur,
        ClientId = Client!.Id,
        VehiculeClientId = Vehicule?.Id,
        Chiffre = BlChiffre,
        Note = Note,
        OrigineId = _origineId,
        RectifieId = _rectifieId,
        Lignes = Lignes.Select(l => l.VersSaisie(RemiseTotalePct)).ToList(),
    };

    // ---------- Caisse ----------

    private async Task RafraichirCaisseAsync() => CaisseOuverte = await _caisse.SessionOuverteAsync() is not null;

    private async Task RafraichirEnAttenteAsync()
    {
        EnAttente.Clear();
        foreach (var d in await _ventes.VentesEnAttenteAsync()) EnAttente.Add(d);
    }

    [RelayCommand]
    private Task OuvrirCaisse() => ExecuterAsync(async () =>
    {
        if (Verifier(await _caisse.OuvrirAsync(FondCaisse), $"Caisse ouverte avec un fond de {FondCaisse:#,0.00} DA."))
            await RafraichirCaisseAsync();
    });
}
