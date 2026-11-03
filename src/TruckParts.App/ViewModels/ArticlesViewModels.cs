using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TruckParts.App.Infrastructure;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;
using TruckParts.Services.Tiers;

namespace TruckParts.App.ViewModels;

/// <summary>Un article a été créé ou modifié : les listes ouvertes se mettent à jour.</summary>
public sealed record ArticleEnregistreMessage(int ArticleId);

/// <summary>
/// Recherche d'articles (F3) : une seule case pour le code, la désignation, toutes les références et le code-barres.
/// La recherche part pendant la frappe ; Entrée ou double-clic ouvre la fiche.
/// </summary>
public sealed partial class ArticlesViewModel : ModuleViewModel, IRecipient<ArticleEnregistreMessage>
{
    private static readonly FamilleResume ToutesFamilles = new(0, "Toutes les familles", null, null, 0);
    private static readonly MarqueVehiculeResume ToutesMarques = new(0, "Tous les camions", 0);
    private static readonly ModeleResume TousModeles = new(0, 0, "", "Tous les modèles", null, null);

    private readonly ArticleService _articles;
    private readonly ReferentielService _referentiels;
    private readonly IServiceProvider _services;
    private readonly DispatcherTimer _minuterie = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private int _numeroRecherche;
    private bool _chargement;
    private readonly bool _peutVendre;
    private int? _aChoisir;

    public ArticlesViewModel(ArticleService articles, ReferentielService referentiels, SessionUtilisateur session, IServiceProvider services)
    {
        _articles = articles;
        _referentiels = referentiels;
        _services = services;
        PeutCreer = session.Peut(Permissions.ArticlesGerer);
        PeutImporter = session.Peut(Permissions.ArticlesImporter);
        _peutVendre = session.Peut(Permissions.VentesVendre);
        _minuterie.Tick += async (_, _) =>
        {
            _minuterie.Stop();
            await RechercherAsync();
        };
        WeakReferenceMessenger.Default.Register(this);
    }

    public bool PeutCreer { get; }
    public bool PeutImporter { get; }

    public ObservableCollection<ArticleResultat> Resultats { get; } = [];
    public ObservableCollection<FamilleResume> Familles { get; } = [];
    public ObservableCollection<MarqueVehiculeResume> MarquesVehicules { get; } = [];
    public ObservableCollection<ModeleResume> Modeles { get; } = [];

    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private FamilleResume? _famille;
    [ObservableProperty] private MarqueVehiculeResume? _marqueVehicule;
    [ObservableProperty] private ModeleResume? _modele;
    [ObservableProperty] private bool _enStockSeulement;
    [ObservableProperty] private bool _inclureInactifs;
    [ObservableProperty] private ArticleResultat? _selection;
    [ObservableProperty] private string _resume = "";

    public override async Task ChargerAsync()
    {
        _chargement = true;
        try
        {
            Familles.Clear();
            Familles.Add(ToutesFamilles);
            foreach (var f in await _referentiels.ListerFamillesAsync()) Familles.Add(f);
            Famille = ToutesFamilles;
            MarquesVehicules.Clear();
            MarquesVehicules.Add(ToutesMarques);
            foreach (var m in await _referentiels.ListerMarquesVehiculesAsync()) MarquesVehicules.Add(m);
            MarqueVehicule = ToutesMarques;
            await ChargerModelesAsync();
        }
        finally
        {
            _chargement = false;
        }
        await RechercherAsync();
    }

    /// <summary>Utilisé par la recherche globale (Ctrl+K) de la barre du haut.</summary>
    public void RechercherTexte(string texte)
    {
        Texte = texte.Trim();
        _minuterie.Stop();
        _ = ExecuterAsync(RechercherAsync);
    }

    // Un article enregistré (souvent depuis sa fiche, qui se ferme) reste choisi dans la liste.
    public void Receive(ArticleEnregistreMessage message)
    {
        _aChoisir = message.ArticleId;
        _ = ExecuterAsync(RechercherAsync);
    }

    partial void OnTexteChanged(string value) => RelancerMinuterie();
    partial void OnFamilleChanged(FamilleResume? value) => RelancerMinuterie();
    partial void OnModeleChanged(ModeleResume? value) => RelancerMinuterie();
    partial void OnEnStockSeulementChanged(bool value) => RelancerMinuterie();
    partial void OnInclureInactifsChanged(bool value) => RelancerMinuterie();

    partial void OnMarqueVehiculeChanged(MarqueVehiculeResume? value)
    {
        if (_chargement) return;
        _ = ExecuterAsync(async () =>
        {
            await ChargerModelesAsync();
            RelancerMinuterie();
        });
    }

    [RelayCommand]
    private Task Rechercher()
    {
        _minuterie.Stop();
        return ExecuterAsync(RechercherAsync);
    }

    /// <summary>
    /// Entrée dans la case de recherche (ou fin d'un scan) : recherche tout de suite et choisit le premier article, sans
    /// ouvrir sa fiche (Ctrl+O, un double-clic ou « Modifier la fiche » l'ouvrent).
    /// </summary>
    [RelayCommand]
    private Task ValiderRecherche() => ExecuterAsync(async () =>
    {
        _minuterie.Stop();
        await RechercherAsync();
        Selection ??= Resultats.FirstOrDefault();
    });

    /// <summary>Article suivant (+1) ou précédent (−1) de la liste.</summary>
    public void ChoisirVoisin(int sens)
    {
        if (Resultats.Count == 0) return;
        var i = Selection is null ? -1 : Resultats.IndexOf(Selection);
        Selection = Resultats[Math.Clamp(i + sens, 0, Resultats.Count - 1)];
    }

    /// <summary>Montre un article dans la liste et le choisit (ex. depuis la palette Ctrl+K).</summary>
    public void Choisir(int articleId, string code)
    {
        _aChoisir = articleId;
        Texte = code;
        _minuterie.Stop();
        _ = ExecuterAsync(RechercherAsync);
    }

    public bool PeutVendre => _peutVendre;

    /// <summary>Ajoute l'article choisi à la vente en comptoir (Ctrl+Entrée).</summary>
    [RelayCommand]
    private void Vendre()
    {
        if (Selection is null || !_peutVendre) return;
        WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("vente-comptoir"));
        WeakReferenceMessenger.Default.Send(new AjouterArticleVenteMessage(Selection.Id));
    }

    [RelayCommand]
    private void EffacerFiltres()
    {
        Texte = "";
        Famille = ToutesFamilles;
        MarqueVehicule = ToutesMarques;
        EnStockSeulement = false;
        InclureInactifs = false;
    }

    [RelayCommand]
    private void Ouvrir(ArticleResultat? article)
    {
        article ??= Selection;
        if (article is null) return;
        OuvrirFiche(_services, article.Id, article.Code);
    }

    [RelayCommand]
    private void Nouveau() => OuvrirFiche(_services, null, null);

    [RelayCommand]
    private void Importer() => WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("import-articles"));

    // Menu du clic droit sur un article de la liste.
    [RelayCommand]
    private void CorrigerStock()
    {
        if (Selection is { } a) OuvrirFiche(_services, a.Id, a.Code, FicheArticleViewModel.OngletStock);
    }

    [RelayCommand]
    private void VoirHistorique()
    {
        if (Selection is { } a) OuvrirFiche(_services, a.Id, a.Code, FicheArticleViewModel.OngletHistorique);
    }

    [RelayCommand]
    private void CopierCode() => Copier(Selection?.Code);

    [RelayCommand]
    private void CopierRefOE() => Copier(Selection?.RefOE);

    private void Copier(string? texte)
    {
        if (string.IsNullOrWhiteSpace(texte)) return;
        try
        {
            System.Windows.Clipboard.SetText(texte);
            Succes($"Copié : {texte}");
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex); // presse-papiers pris par un autre programme
        }
    }

    /// <summary>Ouvre la fiche d'un article dans un nouvel onglet (ou le réactive s'il est déjà ouvert), sur l'onglet voulu.</summary>
    public static void OuvrirFiche(IServiceProvider services, int? id, string? code, int onglet = 0)
    {
        var fiche = services.GetRequiredService<FicheArticleViewModel>();
        fiche.Preparer(id, code);
        fiche.OngletIndex = onglet;
        WeakReferenceMessenger.Default.Send(new OuvrirOngletMessage(fiche));
        // Fiche déjà ouverte dans un onglet : c'est elle qui passe sur l'onglet voulu.
        if (id is { } i && onglet != 0) WeakReferenceMessenger.Default.Send(new AfficherOngletArticleMessage(i, onglet));
    }

    private void RelancerMinuterie()
    {
        if (_chargement) return;
        _minuterie.Stop();
        _minuterie.Start();
    }

    private async Task ChargerModelesAsync()
    {
        Modeles.Clear();
        Modeles.Add(TousModeles);
        if (MarqueVehicule is { Id: > 0 } marque)
            foreach (var m in await _referentiels.ListerModelesAsync(marque.Id)) Modeles.Add(m);
        Modele = TousModeles;
    }

    private async Task RechercherAsync()
    {
        var numero = ++_numeroRecherche;
        var filtre = new FiltreArticles(
            Texte,
            Famille is { Id: > 0 } f ? f.Id : null,
            MarqueVehicule is { Id: > 0 } mv ? mv.Id : null,
            Modele is { Id: > 0 } mo ? mo.Id : null,
            EnStockSeulement, InclureInactifs);
        var resultats = await _articles.RechercherAsync(filtre);
        if (numero != _numeroRecherche) return; // une recherche plus récente est partie entre-temps

        Resultats.Clear();
        foreach (var r in resultats) Resultats.Add(r);
        var demande = _aChoisir is { } id ? Resultats.FirstOrDefault(r => r.Id == id) : null;
        if (demande is not null) _aChoisir = null;
        Selection = demande ?? Resultats.FirstOrDefault();
        Resume = resultats.Count switch
        {
            0 => "Aucun article trouvé.",
            1 => "1 article trouvé.",
            _ when resultats.Count >= filtre.Maximum => $"{filtre.Maximum} premiers articles : précisez la recherche.",
            _ => $"{resultats.Count} articles trouvés.",
        };
    }
}

public sealed partial class LigneReference(Choix<TypeReference> type, string marque, string numero) : ObservableObject
{
    [ObservableProperty] private Choix<TypeReference> _type = type;
    [ObservableProperty] private string _marque = marque;
    [ObservableProperty] private string _numero = numero;
}

public sealed partial class LigneCompatibilite(int modeleId, string modeleNom, int? debut, int? fin, string? note) : ObservableObject
{
    public int ModeleId { get; } = modeleId;
    public string ModeleNom { get; } = modeleNom;
    [ObservableProperty] private int? _anneeDebut = debut;
    [ObservableProperty] private int? _anneeFin = fin;
    [ObservableProperty] private string? _note = note;
}

public sealed partial class LigneComposant(int id, string code, string designation, decimal quantite) : ObservableObject
{
    public int Id { get; } = id;
    public string Code { get; } = code;
    public string Designation { get; } = designation;
    [ObservableProperty] private decimal _quantite = quantite;
}

/// <summary>Fiche article, avec ses onglets Général, Références, Compatibilité, Prix, Stock, Kit, Historique.</summary>
/// <summary>Demande à la fiche ouverte d'un article d'afficher un onglet (clic droit « Corriger le stock », « Historique »).</summary>
public sealed record AfficherOngletArticleMessage(int ArticleId, int Onglet);

public sealed partial class FicheArticleViewModel(
    ArticleService articles,
    ReferentielService referentiels,
    StockService stock,
    FournisseurService fournisseurs,
    SessionUtilisateur session,
    TruckParts.Services.ImagesService images,
    IServiceProvider services) : ModuleViewModel
{
    private int? _id;

    public bool PeutModifier { get; } = session.Peut(Permissions.ArticlesGerer);
    public bool PeutVoirAchats { get; } = session.Peut(Permissions.PrixAchatVoir);
    public bool PeutAjuster { get; } = session.Peut(Permissions.StockAjuster);
    public bool EstNouveau => _id is null;
    public bool PeutAjusterCetArticle => PeutAjuster && !EstNouveau;

    public IReadOnlyList<Choix<EtatArticle>> Etats => Libelles.Etats;
    public IReadOnlyList<Choix<TypeReference>> TypesReference => Libelles.TypesReference;
    public IReadOnlyList<Choix<TypeMouvement>> TypesAjustement { get; } =
        StockService.TypesManuels.Select(t => new Choix<TypeMouvement>(t, Libelles.Mouvement(t))).ToList();

    public ObservableCollection<FamilleResume> Familles { get; } = [];
    public ObservableCollection<MarqueResume> Marques { get; } = [];
    public ObservableCollection<ModeleResume> Modeles { get; } = [];
    public ObservableCollection<LigneReference> References { get; } = [];
    public ObservableCollection<LigneCompatibilite> Compatibilites { get; } = [];
    public ObservableCollection<LigneComposant> Composants { get; } = [];
    public ObservableCollection<MouvementResume> Historique { get; } = [];
    public ObservableCollection<ArticleFourni> Fournisseurs { get; } = [];

    // Général
    [ObservableProperty] private string _codeArticle = "";
    [ObservableProperty] private string _designation = "";
    [ObservableProperty] private FamilleResume? _famille;
    [ObservableProperty] private MarqueResume? _marque;
    // Marque tapée au clavier : une marque connue se complète pendant la frappe ; une nouvelle est créée à l'enregistrement.
    [ObservableProperty] private string _marqueTexte = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(EstEchangeStandard))] private Choix<EtatArticle>? _etat;
    [ObservableProperty] private string _unite = "U";

    /// <summary>Unités proposées : à l'unité (U) ou par jeu (JEU). Une autre unité d'un ancien article reste affichée.</summary>
    public ObservableCollection<string> Unites { get; } = ["U", "JEU"];
    [ObservableProperty] private string? _codeBarres;
    [ObservableProperty] private int _garantieMois;
    [ObservableProperty] private decimal? _poidsKg;
    [ObservableProperty] private string? _notes;
    [ObservableProperty] private bool _actif = true;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CheminPhoto))] private string? _photo;
    [ObservableProperty] private string _dates = "";

    // Prix
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Marges))] private decimal? _prixAchat;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Marges))] private decimal? _pmp;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Marges))] private decimal _prixDetail;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Marges))] private decimal _prixGarage;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Marges))] private decimal _prixRevendeur;
    [ObservableProperty] private decimal _montantConsigne;

    // Stock
    [ObservableProperty] private decimal _stockQte;
    [ObservableProperty] private decimal _stockMin;
    [ObservableProperty] private decimal _stockMax;
    [ObservableProperty] private decimal _stockInitial;
    [ObservableProperty] private string? _emplacementPrincipal;
    [ObservableProperty] private string? _emplacementsSecondaires;

    // Correction manuelle du stock : une opération à part (bouton « Corriger le stock… »), jamais mêlée à
    // « Enregistrer » ; ses erreurs restent dans sa carte.
    [ObservableProperty] private bool _correctionOuverte;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Ecart), nameof(EcartVisible))] [NotifyCanExecuteChangedFor(nameof(AjusterCommand))]
    private decimal _nouvelleQuantite;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(AjusterCommand))] private Choix<TypeMouvement>? _typeAjustement;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(AjusterCommand))] private string? _motifAjustement;
    [ObservableProperty] private string? _erreurAjustement;

    /// <summary>« +5 » ou « −2 » : ce que la correction changera.</summary>
    public string Ecart => NouvelleQuantite - StockQte is var e and not 0 ? $"{(e > 0 ? "+" : "−")}{Math.Abs(e):0.###}" : "";
    public bool EcartVisible => NouvelleQuantite != StockQte;

    // Saisie des lignes
    [ObservableProperty] private ModeleResume? _modeleAAjouter;
    [ObservableProperty] private int? _anneeDebutAAjouter;
    [ObservableProperty] private int? _anneeFinAAjouter;
    [ObservableProperty] private string? _composantAAjouter;
    [ObservableProperty] private bool _estKit;

    public string? CheminPhoto => string.IsNullOrEmpty(Photo) ? null : images.Assurer(Photo);

    /// <summary>La consigne ne concerne que les pièces en échange standard.</summary>
    public bool EstEchangeStandard => Etat?.Valeur == EtatArticle.EchangeStandard;

    /// <summary>Marge du prix de vente sur le coût (PMP, sinon dernier prix d'achat).</summary>
    public string Marges
    {
        get
        {
            var cout = Pmp is > 0 ? Pmp.Value : PrixAchat ?? 0;
            if (!PeutVoirAchats || cout <= 0 || PrixDetail <= 0) return "";
            return $"{Traduction.T("Marge")} : {PrixDetail - cout:#,0.00} DA ({(PrixDetail - cout) / cout:P0})";
        }
    }

    public const int OngletStock = 4;
    public const int OngletHistorique = 6;

    /// <summary>Onglet affiché (Général, Références… Stock = 4, Historique = 6).</summary>
    [ObservableProperty] private int _ongletIndex;

    public void Preparer(int? id, string? code)
    {
        _id = id;
        if (!WeakReferenceMessenger.Default.IsRegistered<AfficherOngletArticleMessage>(this))
            WeakReferenceMessenger.Default.Register<FicheArticleViewModel, AfficherOngletArticleMessage>(this, static (fiche, m) =>
            {
                if (fiche._id == m.ArticleId) fiche.OngletIndex = m.Onglet;
            });
        Initialiser(new ModuleDefinition(
            id is null ? $"article-nouveau-{Guid.NewGuid():N}" : $"article-{id}",
            id is null ? "Nouvel article" : $"Article {code}",
            "", "2", "Fiche article"));
    }

    public override async Task ChargerAsync()
    {
        Familles.Clear();
        foreach (var f in await referentiels.ListerFamillesAsync()) Familles.Add(f);
        Marques.Clear();
        foreach (var m in await referentiels.ListerMarquesFabricantsAsync()) Marques.Add(m);
        Modeles.Clear();
        foreach (var m in await referentiels.ListerModelesAsync()) Modeles.Add(m);
        TypeAjustement = TypesAjustement[0];

        if (_id is null)
        {
            Etat = Etats[0];
            return;
        }
        await RelireAsync(_id.Value);
    }

    private async Task RelireAsync(int id)
    {
        var f = await articles.LireAsync(id);
        if (f is null)
        {
            Erreur("Cet article n'existe plus.");
            return;
        }

        CodeArticle = f.Code;
        Designation = f.Designation;
        Famille = Familles.FirstOrDefault(x => x.Id == f.FamilleId);
        Marque = Marques.FirstOrDefault(x => x.Id == f.MarqueFabricantId);
        MarqueTexte = Marque?.Nom ?? "";
        Etat = Etats.First(e => e.Valeur == f.Etat);
        var unite = string.IsNullOrWhiteSpace(f.Unite) ? "U" : f.Unite.Trim().ToUpperInvariant();
        if (!Unites.Contains(unite)) Unites.Add(unite);
        Unite = unite;
        CodeBarres = f.CodeBarres;
        GarantieMois = f.GarantieMois;
        PoidsKg = f.PoidsKg;
        Notes = f.Notes;
        Actif = f.Actif;
        Photo = f.Photo;
        PrixAchat = f.PrixAchatDernier;
        Pmp = f.Pmp;
        PrixDetail = f.PrixDetail;
        PrixGarage = f.PrixGarage;
        PrixRevendeur = f.PrixRevendeur;
        MontantConsigne = f.MontantConsigne;
        EstKit = f.EstKit;
        StockQte = f.StockQte;
        StockMin = f.StockMin;
        StockMax = f.StockMax;
        RemettreCorrection();
        EmplacementPrincipal = f.EmplacementPrincipal;
        EmplacementsSecondaires = string.Join(", ", f.EmplacementsSecondaires);
        Dates = $"Créé le {DateUtcVersLocale.Formater(f.CreeLeUtc!.Value)} · modifié le {DateUtcVersLocale.Formater(f.ModifieLeUtc!.Value)}";

        References.Clear();
        foreach (var r in f.References)
            References.Add(new LigneReference(TypesReference.First(t => t.Valeur == r.Type), r.Marque ?? "", r.Numero));
        Compatibilites.Clear();
        foreach (var c in f.Compatibilites)
            Compatibilites.Add(new LigneCompatibilite(c.ModeleVehiculeId, c.ModeleNom ?? "", c.AnneeDebut, c.AnneeFin, c.Note));
        Composants.Clear();
        foreach (var c in f.Composants)
            Composants.Add(new LigneComposant(c.ComposantId, c.Code ?? "", c.Designation ?? "", c.Quantite));

        Historique.Clear();
        foreach (var m in await stock.ListerAsync(new FiltreMouvements(ArticleId: id, Maximum: 500))) Historique.Add(m);
        Fournisseurs.Clear();
        foreach (var ligne in await fournisseurs.FournisseursDeLArticleAsync(id)) Fournisseurs.Add(ligne);
    }

    [RelayCommand]
    private void OuvrirFournisseur(ArticleFourni? ligne)
    {
        if (ligne is not null) FournisseursViewModel.OuvrirFiche(services, ligne.FournisseurId, ligne.FournisseurCode);
    }

    /// <summary>
    /// Marque tapée : la marque connue du même nom (sans tenir compte des majuscules), sinon une nouvelle marque créée et
    /// gardée pour les prochains articles. Case vide : pas de marque.
    /// </summary>
    private async Task<bool> ResoudreMarqueAsync()
    {
        var texte = (MarqueTexte ?? "").Trim();
        if (texte.Length == 0)
        {
            Marque = null;
            return true;
        }
        if (Marques.FirstOrDefault(m => string.Equals(m.Nom, texte, StringComparison.CurrentCultureIgnoreCase)) is { } connue)
        {
            Marque = connue;
            return true;
        }
        var cree = await referentiels.CreerMarqueFabricantAsync(texte);
        if (!cree.Ok)
        {
            Erreur(cree.Erreur!);
            return false;
        }
        Marque = new MarqueResume(cree.Valeur, texte, 0);
        Marques.Add(Marque);
        return true;
    }

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        if (!await ResoudreMarqueAsync()) return;
        var fiche = new ArticleFiche
        {
            Id = _id,
            Code = CodeArticle,
            Designation = Designation,
            FamilleId = Famille?.Id,
            MarqueFabricantId = Marque?.Id,
            Etat = Etat?.Valeur ?? EtatArticle.Neuf,
            Unite = Unite,
            CodeBarres = CodeBarres,
            GarantieMois = GarantieMois,
            PoidsKg = PoidsKg,
            Photo = Photo,
            Notes = Notes,
            PrixAchatDernier = PrixAchat,
            PrixDetail = PrixDetail,
            PrixGarage = PrixGarage,
            PrixRevendeur = PrixRevendeur,
            MontantConsigne = MontantConsigne,
            EstKit = EstKit,
            StockMin = StockMin,
            StockMax = StockMax,
            StockInitial = _id is null ? StockInitial : 0,
            Actif = Actif,
            EmplacementPrincipal = EmplacementPrincipal,
            EmplacementsSecondaires = (EmplacementsSecondaires ?? "")
                .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            References = References.Select(r => new ReferenceSaisie(r.Type.Valeur, r.Marque, r.Numero)).ToList(),
            Compatibilites = Compatibilites.Select(c => new CompatibiliteSaisie(c.ModeleId, c.AnneeDebut, c.AnneeFin, c.Note)).ToList(),
            Composants = Composants.Select(c => new ComposantSaisie(c.Id, c.Quantite)).ToList(),
        };

        ErreurAjustement = null;
        var resultat = await articles.EnregistrerAsync(fiche);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur ?? "Enregistrement impossible.");
            return;
        }
        var etaitNouveau = _id is null;
        _id = resultat.Valeur;
        await RelireAsync(resultat.Valeur);
        Renommer($"Article {CodeArticle}");
        OnPropertyChanged(nameof(EstNouveau));
        OnPropertyChanged(nameof(PeutAjusterCetArticle));
        Succes(etaitNouveau ? $"Article {CodeArticle} créé." : "Modifications enregistrées.");
        WeakReferenceMessenger.Default.Send(new ArticleEnregistreMessage(resultat.Valeur));
        // Enregistré : la fiche se ferme et l'on revient à l'écran d'avant (la liste des articles, le plus souvent).
        WeakReferenceMessenger.Default.Send(new FermerOngletMessage(this));
    });

    [RelayCommand]
    private void AjouterReference() => References.Add(new LigneReference(TypesReference[0], "", ""));

    [RelayCommand]
    private void RetirerReference(LigneReference? ligne)
    {
        if (ligne is not null) References.Remove(ligne);
    }

    [RelayCommand]
    private void AjouterCompatibilite()
    {
        if (ModeleAAjouter is not { } modele)
        {
            Erreur("Choisissez d'abord le modèle de camion.");
            return;
        }
        Compatibilites.Add(new LigneCompatibilite(modele.Id, $"{modele.MarqueNom} {modele.Nom}", AnneeDebutAAjouter, AnneeFinAAjouter, modele.Moteur));
        ModeleAAjouter = null;
        AnneeDebutAAjouter = AnneeFinAAjouter = null;
        Message = null;
    }

    [RelayCommand]
    private void RetirerCompatibilite(LigneCompatibilite? ligne)
    {
        if (ligne is not null) Compatibilites.Remove(ligne);
    }

    [RelayCommand]
    private Task AjouterComposant() => ExecuterAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(ComposantAAjouter)) return;
        var trouve = (await articles.RechercherAsync(new FiltreArticles(ComposantAAjouter, Maximum: 1))).FirstOrDefault();
        if (trouve is null)
        {
            Erreur($"Aucun article ne correspond à « {ComposantAAjouter} ».");
            return;
        }
        if (trouve.Id == _id || Composants.Any(c => c.Id == trouve.Id))
        {
            Erreur($"{trouve.Code} est déjà dans le kit ou c'est le kit lui-même.");
            return;
        }
        Composants.Add(new LigneComposant(trouve.Id, trouve.Code, trouve.Designation, 1));
        ComposantAAjouter = "";
        Message = null;
    });

    [RelayCommand]
    private void RetirerComposant(LigneComposant? ligne)
    {
        if (ligne is not null) Composants.Remove(ligne);
    }

    [RelayCommand]
    private void OuvrirComposant(LigneComposant? ligne)
    {
        if (ligne is not null) ArticlesViewModel.OuvrirFiche(services, ligne.Id, ligne.Code);
    }

    // Un réglage changé (emplacement, minimum…) efface une ancienne erreur de correction : elle ne le concernait pas.
    partial void OnEmplacementPrincipalChanged(string? value) => ErreurAjustement = null;
    partial void OnEmplacementsSecondairesChanged(string? value) => ErreurAjustement = null;
    partial void OnStockMinChanged(decimal value) => ErreurAjustement = null;
    partial void OnStockMaxChanged(decimal value) => ErreurAjustement = null;
    partial void OnNouvelleQuantiteChanged(decimal value) => ErreurAjustement = null;
    partial void OnMotifAjustementChanged(string? value) => ErreurAjustement = null;
    partial void OnStockQteChanged(decimal value)
    {
        OnPropertyChanged(nameof(Ecart));
        OnPropertyChanged(nameof(EcartVisible));
        AjusterCommand.NotifyCanExecuteChanged();
    }

    /// <summary>La correction repart du stock actuel, sans motif.</summary>
    private void RemettreCorrection()
    {
        NouvelleQuantite = StockQte;
        MotifAjustement = "";
        TypeAjustement ??= TypesAjustement.FirstOrDefault();
        ErreurAjustement = null;
    }

    [RelayCommand]
    private void OuvrirCorrection()
    {
        RemettreCorrection();
        CorrectionOuverte = true;
    }

    [RelayCommand]
    private void AnnulerCorrection()
    {
        RemettreCorrection();
        CorrectionOuverte = false;
    }

    private bool PeutAjusterMaintenant() =>
        TypeAjustement is not null && NouvelleQuantite != StockQte && !string.IsNullOrWhiteSpace(MotifAjustement);

    [RelayCommand(CanExecute = nameof(PeutAjusterMaintenant))]
    private Task Ajuster() => ExecuterAsync(async () =>
    {
        if (_id is not { } id || TypeAjustement is null) return;
        if (!Dialogues.Confirmer($"Passer le stock de {CodeArticle} de {StockQte:0.###} à {NouvelleQuantite:0.###} ({TypeAjustement.Libelle}) ?")) return;
        var r = await stock.AjusterAsync(id, NouvelleQuantite, TypeAjustement.Valeur, MotifAjustement);
        if (!r.Ok)
        {
            ErreurAjustement = Traduction.T(r.Erreur ?? "L'ajustement a échoué.");
            return;
        }
        await RelireAsync(id);
        CorrectionOuverte = false;
        Succes("Stock ajusté.");
        WeakReferenceMessenger.Default.Send(new ArticleEnregistreMessage(id));
    });

    [RelayCommand]
    private void ChoisirPhoto()
    {
        var source = Dialogues.ChoisirFichier("Photo de l'article", Dialogues.FiltreImages);
        if (source is null) return;
        try
        {
            var nom = $"article_{Guid.NewGuid():N}{Path.GetExtension(source).ToLowerInvariant()}";
            File.Copy(source, images.Chemin(nom));
            images.Publier(nom);
            Photo = nom;
            Succes("Photo chargée. Cliquez sur « Enregistrer » pour la garder.");
        }
        catch (IOException ex)
        {
            Erreur($"Impossible de copier la photo : {ex.Message}");
        }
    }

    [RelayCommand]
    private void RetirerPhoto() => Photo = null;
}
