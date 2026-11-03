using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Achats;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Etiquettes;
using TruckParts.Services.Securite;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.App.ViewModels;

/// <summary>Demande d'impression d'un document d'achat ou d'un bon de sortie (modèle A4).</summary>
public sealed record ImprimerAchatMessage(int DocumentId);

/// <summary>Un document d'achat vient d'être validé : les listes se rafraîchissent.</summary>
public sealed record AchatValideMessage(int DocumentId, TypeAchat Type);

/// <summary>Ouvre les règlements fournisseurs sur un fournisseur.</summary>
public sealed record OuvrirReglementsFournisseurMessage(int FournisseurId);

/// <summary>Choix d'un fournisseur dans une liste qui se filtre pendant la frappe (nom, téléphone, code, NIF).</summary>
public sealed partial class SelecteurFournisseur : ObservableObject
{
    private readonly FournisseurService _fournisseurs;
    private readonly DispatcherTimer _minuterie = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public SelecteurFournisseur(FournisseurService fournisseurs)
    {
        _fournisseurs = fournisseurs;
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
            var liste = await _fournisseurs.RechercherAsync(new FiltreFournisseurs(texte, Maximum: maximum));
            Resultats.Clear();
            foreach (var f in liste) Resultats.Add(f);
            Selection = Resultats.FirstOrDefault();
            EnRecherche = afficher;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
    }

    /// <summary>Toute la liste des fournisseurs, pour en choisir un sans rien taper.</summary>
    [RelayCommand]
    private Task MontrerTous()
    {
        _minuterie.Stop();
        return ChargerAsync(Texte, 500, true);
    }

    public ObservableCollection<FournisseurResume> Resultats { get; } = [];

    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private bool _enRecherche;
    [ObservableProperty] private FournisseurResume? _selection;

    public event Action<FournisseurResume>? Choisi;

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

    /// <summary>
    /// Entrée : le fournisseur choisi dans la liste ; si la liste n'est pas encore là (Entrée tapé vite), la recherche part
    /// tout de suite et le premier trouvé est pris ; case vide : la liste complète s'ouvre.
    /// </summary>
    [RelayCommand]
    private async Task Choisir(FournisseurResume? fournisseur)
    {
        if (fournisseur is null && !EnRecherche)
        {
            _minuterie.Stop();
            if (string.IsNullOrWhiteSpace(Texte))
            {
                await ChargerAsync("", 500, true);
                return;
            }
            await ChargerAsync(Texte, 30, false);
        }
        fournisseur ??= Selection;
        if (fournisseur is null)
        {
            EnRecherche = true; // « aucun fournisseur ne correspond » s'affiche dans la liste
            return;
        }
        EnRecherche = false;
        Texte = "";
        Choisi?.Invoke(fournisseur);
    }

    [RelayCommand]
    private void Fermer()
    {
        EnRecherche = false;
        Texte = "";
    }
}

public sealed partial class AchatListe(AchatResume resume) : ObservableObject
{
    public AchatResume Resume { get; } = resume;
    [ObservableProperty] private bool _coche;
}

/// <summary>
/// Liste d'un type de document d'achat : recherche, détail, impression ; selon le type, recevoir ou clôturer une commande,
/// facturer des réceptions, imprimer les étiquettes d'une réception, payer.
/// </summary>
public abstract partial class AchatsViewModel : ModuleViewModel, IRecipient<AchatValideMessage>
{
    private readonly AchatService _achats;
    private readonly EtiquetteService _etiquettes;
    private readonly IServiceProvider _services;

    protected AchatsViewModel(TypeAchat type, AchatService achats, EtiquetteService etiquettes, SessionUtilisateur session, IServiceProvider services)
    {
        Type = type;
        _achats = achats;
        _etiquettes = etiquettes;
        _services = services;
        PeutModifier = session.Peut(type == TypeAchat.Sortie ? Permissions.StockSortie : Permissions.AchatsGerer);
        PeutPayer = session.Peut(Permissions.AchatsPayer);
        WeakReferenceMessenger.Default.Register(this);
    }

    public TypeAchat Type { get; }
    public bool PeutModifier { get; }
    public bool PeutPayer { get; }
    public string TitreListe => Type switch
    {
        TypeAchat.Commande => "Commandes fournisseurs",
        TypeAchat.Reception => "Réceptions",
        TypeAchat.Facture => "Factures fournisseurs",
        TypeAchat.Retour => "Retours fournisseurs",
        _ => "Bons de sortie",
    };
    public string TexteNouveau => Type switch
    {
        TypeAchat.Commande => "Nouvelle commande",
        TypeAchat.Reception => "Réception sans commande",
        TypeAchat.Facture => "Nouvelle facture",
        TypeAchat.Retour => "Nouveau retour",
        _ => "Nouveau bon de sortie",
    };
    public bool EstCommande => Type == TypeAchat.Commande;
    public bool EstReception => Type == TypeAchat.Reception;
    public bool AvecDette => Type is TypeAchat.Reception or TypeAchat.Facture or TypeAchat.Retour;
    public bool AvecFournisseur => Type != TypeAchat.Sortie;

    public ObservableCollection<AchatListe> Liste { get; } = [];

    [ObservableProperty] private DateTime? _du = DateTime.Today.AddDays(-60);
    [ObservableProperty] private DateTime? _au = DateTime.Today;
    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private bool _nonPayesSeulement;
    [ObservableProperty] private bool _nonFacturesSeulement;
    [ObservableProperty] private bool _ouvertesSeulement;
    [ObservableProperty] private bool _brouillons;
    [ObservableProperty] private AchatListe? _selection;
    [ObservableProperty] private AchatDetail? _detail;
    [ObservableProperty] private string _resume = "";

    public bool EstBrouillon => Detail?.Statut == StatutAchat.Brouillon;
    public bool EstCommandeOuverte => Detail is { Type: TypeAchat.Commande, Statut: StatutAchat.Valide, Cloturee: false } d && d.Etat != EtatCommande.Recue;
    public bool EstValide => Detail?.Statut == StatutAchat.Valide;

    public override Task ChargerAsync() => RechercherAsync();

    public void Receive(AchatValideMessage message)
    {
        if (message.Type == Type || message.Type == TypeAchat.Reception && Type is TypeAchat.Commande or TypeAchat.Facture || message.Type == TypeAchat.Facture && Type == TypeAchat.Reception)
            _ = ExecuterAsync(RechercherAsync);
    }

    partial void OnSelectionChanged(AchatListe? value) =>
        _ = ExecuterAsync(async () => Detail = value is null ? null : await _achats.LireAsync(value.Resume.Id));

    partial void OnDetailChanged(AchatDetail? value)
    {
        OnPropertyChanged(nameof(EstBrouillon));
        OnPropertyChanged(nameof(EstCommandeOuverte));
        OnPropertyChanged(nameof(EstValide));
    }

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(RechercherAsync);

    [RelayCommand]
    private void Nouveau() => AchatEditeurViewModel.Ouvrir(_services, new AchatSaisie { Type = Type }, TexteNouveau);

    [RelayCommand]
    private Task Modifier() => ExecuterAsync(async () =>
    {
        if (Detail is not { Statut: StatutAchat.Brouillon } d) return;
        var saisie = await _achats.ReprendreAsync(d.Id);
        if (saisie is not null) AchatEditeurViewModel.Ouvrir(_services, saisie, $"{d.TypeLibelle} (brouillon)");
    });

    [RelayCommand]
    private Task SupprimerBrouillon() => ExecuterAsync(async () =>
    {
        if (Detail is not { Statut: StatutAchat.Brouillon } d || !Dialogues.Confirmer("Supprimer ce brouillon ?")) return;
        if (Verifier(await _achats.SupprimerBrouillonAsync(d.Id), "Brouillon supprimé."))
        {
            Detail = null;
            await RechercherAsync();
        }
    });

    [RelayCommand]
    private void Imprimer()
    {
        if (Detail is { Statut: StatutAchat.Valide } d) WeakReferenceMessenger.Default.Send(new ImprimerAchatMessage(d.Id));
    }

    [RelayCommand]
    private Task Recevoir() => ExecuterAsync(async () =>
    {
        if (Detail is not { Type: TypeAchat.Commande } d) return;
        var r = await _achats.ReceptionDepuisCommandeAsync(d.Id);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        AchatEditeurViewModel.Ouvrir(_services, r.Valeur!, $"Réception de {d.Numero}");
    });

    [RelayCommand]
    private Task Cloturer() => ExecuterAsync(async () =>
    {
        if (Detail is not { Type: TypeAchat.Commande } d) return;
        if (!Dialogues.Confirmer($"Clôturer la commande {d.Numero} ? Ce qui n'est pas encore arrivé ne sera plus attendu.")) return;
        if (Verifier(await _achats.CloturerCommandeAsync(d.Id), $"Commande {d.Numero} clôturée."))
        {
            await RechercherAsync();
            Detail = await _achats.LireAsync(d.Id);
        }
    });

    /// <summary>Réceptions cochées (d'un même fournisseur) → facture fournisseur.</summary>
    [RelayCommand]
    private void Facturer()
    {
        var coches = Liste.Where(l => l.Coche).Select(l => l.Resume).ToList();
        if (coches.Count == 0 && Selection is { } s) coches.Add(s.Resume);
        coches = coches.Where(c => c.Statut == StatutAchat.Valide && c.FactureNumero is null).ToList();
        if (coches.Count == 0)
        {
            Erreur("Cochez les réceptions à facturer (validées, pas encore facturées).");
            return;
        }
        if (coches.Select(c => c.FournisseurId).Distinct().Count() > 1)
        {
            Erreur("Les réceptions cochées doivent être du même fournisseur.");
            return;
        }
        AchatEditeurViewModel.Ouvrir(_services, new AchatSaisie
        {
            Type = TypeAchat.Facture, FournisseurId = coches[0].FournisseurId, Receptions = coches.Select(c => c.Id).ToList(),
        }, "Facture fournisseur");
    }

    /// <summary>Étiquettes des pièces reçues : une par pièce, avec l'emplacement où la ranger.</summary>
    [RelayCommand]
    private Task Etiquettes() => ExecuterAsync(async () =>
    {
        if (Detail is not { } d) return;
        var demandes = d.Lignes.Where(l => l.ArticleId is not null).Select(l => (l.ArticleId!.Value, (int)Math.Ceiling(l.Quantite))).ToList();
        var etiquettes = await _etiquettes.ArticlesAsync(demandes);
        if (etiquettes.Count == 0)
        {
            Erreur("Aucune étiquette à imprimer.");
            return;
        }
        ImpressionEtiquettes.ApercuArticles(etiquettes, FormatEtiquette.ArticleRouleau, avecPrix: false);
    });

    [RelayCommand]
    private void Payer()
    {
        if (Detail?.FournisseurId is not { } f) return;
        WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("reglements-fournisseurs"));
        WeakReferenceMessenger.Default.Send(new OuvrirReglementsFournisseurMessage(f));
    }

    private async Task RechercherAsync()
    {
        var liste = await _achats.ListerAsync(new FiltreAchats(Type, DuUtc: Du?.Date.ToUniversalTime(), AuUtc: Au?.Date.AddDays(1).ToUniversalTime(),
            Texte: Texte, NonPayesSeulement: NonPayesSeulement, NonFacturesSeulement: NonFacturesSeulement, CommandesOuvertes: OuvertesSeulement,
            Statut: Brouillons ? StatutAchat.Brouillon : null));
        Liste.Clear();
        foreach (var a in liste) Liste.Add(new AchatListe(a));
        var valides = liste.Where(a => a.Statut == StatutAchat.Valide).ToList();
        Resume = $"{liste.Count} {Traduction.T("document(s)")} · {Traduction.T("total")} {valides.Sum(a => a.Montant):#,0.00} DA" + (AvecDette ? $" · {Traduction.T("reste")} {valides.Sum(a => a.Reste):#,0.00} DA" : "");
    }
}

public sealed class CommandesFournisseursViewModel(AchatService a, EtiquetteService e, SessionUtilisateur s, IServiceProvider p) : AchatsViewModel(TypeAchat.Commande, a, e, s, p);
public sealed class ReceptionsViewModel(AchatService a, EtiquetteService e, SessionUtilisateur s, IServiceProvider p) : AchatsViewModel(TypeAchat.Reception, a, e, s, p);
public sealed class FacturesFournisseursViewModel(AchatService a, EtiquetteService e, SessionUtilisateur s, IServiceProvider p) : AchatsViewModel(TypeAchat.Facture, a, e, s, p);
public sealed class RetoursFournisseursViewModel(AchatService a, EtiquetteService e, SessionUtilisateur s, IServiceProvider p) : AchatsViewModel(TypeAchat.Retour, a, e, s, p);
public sealed class BonsSortieViewModel(AchatService a, EtiquetteService e, SessionUtilisateur s, IServiceProvider p) : AchatsViewModel(TypeAchat.Sortie, a, e, s, p);

/// <summary>Une ligne en cours de saisie dans un achat.</summary>
public sealed partial class LigneAchatEdition : ObservableObject
{
    public int? ArticleId { get; init; }
    public string Code { get; init; } = "";
    public int? LigneCommandeId { get; init; }
    public decimal StockAvant { get; init; }
    public decimal Pmp { get; init; }
    public decimal PoidsKg { get; init; }
    public bool EstLibre => ArticleId is null;

    [ObservableProperty] private string _designation = "";
    [ObservableProperty] private string? _referenceFournisseur;
    [ObservableProperty] private string? _emplacement;
    [ObservableProperty] private bool _mouvementeStock = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private decimal _quantite = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private decimal _prixUnitaire;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private decimal _remisePct;

    /// <summary>En devise du document (le taux est appliqué dans les totaux).</summary>
    public decimal Total => Math.Round(Quantite * PrixUnitaire * (1 - RemisePct / 100m), 2, MidpointRounding.AwayFromZero);

    public LigneAchatSaisie VersSaisie() =>
        new(ArticleId, Quantite, PrixUnitaire, RemisePct, Designation, ReferenceFournisseur, Emplacement, LigneCommandeId, MouvementeStock, PoidsKg);
}

public sealed partial class FraisEdition : ObservableObject
{
    [ObservableProperty] private Choix<TypeFrais>? _type;
    [ObservableProperty] private string? _libelle;
    [ObservableProperty] private decimal _montant;
    [ObservableProperty] private Choix<RepartitionFrais>? _repartition;
    [ObservableProperty] private bool _payeAuFournisseur;

    public FraisSaisie VersSaisie() =>
        new(Type?.Valeur ?? TypeFrais.Autre, Montant, Repartition?.Valeur ?? RepartitionFrais.Valeur, Libelle, PayeAuFournisseur);
}

/// <summary>
/// Saisie d'un document d'achat dans son propre onglet : commande, réception (d'une commande ou libre, avec frais
/// d'approche, devise et emplacement de rangement), facture fournisseur (sur réceptions ou directe), retour, bon de sortie.
/// </summary>
public sealed partial class AchatEditeurViewModel : ModuleViewModel
{
    private readonly AchatService _achats;
    private readonly ArticleService _articles;
    private readonly FournisseurService _fournisseurs;
    private AchatSaisie _saisie = new();

    public AchatEditeurViewModel(AchatService achats, ArticleService articles, FournisseurService fournisseurs, SessionUtilisateur session)
    {
        _achats = achats;
        _articles = articles;
        _fournisseurs = fournisseurs;
        SelecteurFournisseur = new SelecteurFournisseur(fournisseurs);
        SelecteurFournisseur.Choisi += f => _ = ExecuterAsync(() => DefinirFournisseurAsync(f));
        PeutVoirPrix = session.Peut(Permissions.PrixAchatVoir) || session.Peut(Permissions.AchatsGerer);
        PeutCreerArticle = session.Peut(Permissions.ArticlesGerer);
    }

    public bool PeutCreerArticle { get; }

    public static void Ouvrir(IServiceProvider services, AchatSaisie saisie, string titre)
    {
        var editeur = services.GetRequiredService<AchatEditeurViewModel>();
        editeur.Preparer(saisie, titre);
        WeakReferenceMessenger.Default.Send(new OuvrirOngletMessage(editeur));
    }

    public void Preparer(AchatSaisie saisie, string titre)
    {
        _saisie = saisie;
        Initialiser(new ModuleDefinition(saisie.Id is { } id ? $"achat-{id}" : $"achat-nouveau-{Guid.NewGuid():N}", titre, "", "5", "Document d'achat"));
    }

    public SelecteurFournisseur SelecteurFournisseur { get; }
    public bool PeutVoirPrix { get; }
    public IReadOnlyList<Choix<TypeFrais>> TypesFrais { get; } =
        Enum.GetValues<TypeFrais>().Select(t => new Choix<TypeFrais>(t, TypesAchat.Frais(t))).ToList();
    public IReadOnlyList<Choix<RepartitionFrais>> Repartitions { get; } =
        [new(RepartitionFrais.Valeur, "Selon la valeur"), new(RepartitionFrais.Poids, "Selon le poids"), new(RepartitionFrais.Quantite, "Selon les quantités")];
    public IReadOnlyList<string> Devises { get; } = ["DA", "EUR", "USD", "TRY", "CNY"];
    public IReadOnlyList<string> Motifs => Type == TypeAchat.Sortie ? TypesAchat.MotifsSortie : TypesAchat.MotifsRetour;

    public TypeAchat Type => _saisie.Type;
    public string TypeLibelle => TypesAchat.Libelle(Type);
    public bool AvecFournisseur => Type != TypeAchat.Sortie;
    public bool AvecFrais => Type is TypeAchat.Reception or TypeAchat.Facture && Receptions.Count == 0;
    public bool AvecEmplacement => Type is TypeAchat.Reception or TypeAchat.Facture;
    public bool AvecMotif => Type is TypeAchat.Retour or TypeAchat.Sortie;
    public bool AvecPrix => Type != TypeAchat.Sortie;
    public bool EstFactureSurReceptions => Type == TypeAchat.Facture && Receptions.Count > 0;
    public bool AvecLignes => !EstFactureSurReceptions;
    public bool EstRetour => Type == TypeAchat.Retour;
    public bool EstImport => Devise != "DA";
    public bool AvecLivraisonPrevue => Type == TypeAchat.Commande;
    public bool AvecEcheance => Type is TypeAchat.Reception or TypeAchat.Facture;
    public bool AvecReferenceFournisseur => Type is TypeAchat.Reception or TypeAchat.Facture or TypeAchat.Retour;

    public ObservableCollection<LigneAchatEdition> Lignes { get; } = [];
    public ObservableCollection<FraisEdition> Frais { get; } = [];
    public ObservableCollection<AchatListe> Receptions { get; } = [];
    public ObservableCollection<ArticleResultat> ResultatsArticles { get; } = [];

    [ObservableProperty] private FournisseurResume? _fournisseur;
    [ObservableProperty] private string? _commandeNumero;
    [ObservableProperty] private string? _referenceFournisseur;
    [ObservableProperty] private DateTime? _dateEcheance;
    [ObservableProperty] private DateTime? _dateLivraisonPrevue;
    [ObservableProperty] private string _devise = "DA";
    [ObservableProperty] private decimal _tauxChange = 1;
    [ObservableProperty] private decimal? _montantFacture;
    [ObservableProperty] private string? _motif;
    [ObservableProperty] private string? _note;
    [ObservableProperty] private string _recherche = "";
    [ObservableProperty] private bool _resultatsVisibles;
    [ObservableProperty] private ArticleResultat? _resultatSelection;
    // Quantité de l'article choisi : demandée avant l'ajout (case « Quantité »), pré-remplie par « 10*F1 ».
    [ObservableProperty] private decimal _quantiteChoisie = 1;

    /// <summary>Demande à la vue de mettre le curseur dans la case « Quantité » de l'article choisi.</summary>
    public event EventHandler? FocusQuantite;

    /// <summary>Puis dans la case « Prix » (prix d'achat de cet arrivage).</summary>
    public event EventHandler? FocusPrix;

    [ObservableProperty] private decimal _prixChoisi;
    [ObservableProperty] private LigneAchatProposee? _apercuChoisi;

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

    // L'article choisi change : son stock et son dernier prix d'achat (proposé dans « Prix »).
    partial void OnResultatSelectionChanged(ArticleResultat? value) => _ = ChargerApercuAsync(value);

    private async Task ChargerApercuAsync(ArticleResultat? article)
    {
        ApercuChoisi = null;
        PrixChoisi = 0;
        if (article is null) return;
        try
        {
            var p = await _achats.PreparerLigneAsync(article.Id, Fournisseur?.Id);
            if (!ReferenceEquals(ResultatSelection, article) || p is null) return;
            ApercuChoisi = p;
            PrixChoisi = p.Prix;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
    }

    // ---------- Nouvel article créé sans quitter l'écran ----------

    [ObservableProperty] private bool _nouvelArticleOuvert;
    [ObservableProperty] private string _naDesignation = "";
    [ObservableProperty] private string _naReferenceOe = "";
    [ObservableProperty] private string _naMarque = "";
    [ObservableProperty] private decimal _naPrixVente;
    [ObservableProperty] private string _naEmplacement = "";

    /// <summary>Le texte tapé sert de point de départ : un numéro va dans la référence OE, des mots dans la désignation.</summary>
    [RelayCommand]
    private void OuvrirNouvelArticle()
    {
        if (!PeutCreerArticle) return;
        var texte = (Recherche ?? "").Trim();
        var etoile = texte.IndexOf('*');
        if (etoile > 0) texte = texte[(etoile + 1)..].Trim();
        var ressembleAReference = texte.Length > 0 && texte.Any(char.IsDigit) && !texte.Contains(' ');
        NaReferenceOe = ressembleAReference ? texte : "";
        NaDesignation = ressembleAReference ? "" : texte;
        NaMarque = "";
        NaPrixVente = 0;
        NaEmplacement = "";
        ResultatsVisibles = false;
        NouvelArticleOuvert = true;
        Message = null;
    }

    [RelayCommand]
    private void AnnulerNouvelArticle()
    {
        NouvelArticleOuvert = false;
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Crée la fiche (désignation, référence OE, prix de vente, emplacement) puis passe à sa quantité et son prix d'achat.</summary>
    [RelayCommand]
    private Task CreerNouvelArticle() => ExecuterAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(NaDesignation))
        {
            Erreur("Indiquez la désignation du nouvel article.");
            return;
        }
        var fiche = new ArticleFiche
        {
            Designation = NaDesignation.Trim(),
            PrixDetail = NaPrixVente,
            EmplacementPrincipal = string.IsNullOrWhiteSpace(NaEmplacement) ? null : NaEmplacement.Trim(),
            References = string.IsNullOrWhiteSpace(NaReferenceOe) ? [] : [new ReferenceSaisie(TypeReference.OE, string.IsNullOrWhiteSpace(NaMarque) ? null : NaMarque.Trim(), NaReferenceOe.Trim())],
        };
        var r = await _articles.EnregistrerAsync(fiche);
        if (!r.Ok)
        {
            Erreur(r.Erreur ?? "Création impossible.");
            return;
        }
        var cree = (await _articles.RechercherAsync(new FiltreArticles(NaReferenceOe.Length > 0 ? NaReferenceOe : NaDesignation, InclureInactifs: true, Maximum: 50)))
            .FirstOrDefault(a => a.Id == r.Valeur);
        NouvelArticleOuvert = false;
        WeakReferenceMessenger.Default.Send(new ArticleEnregistreMessage(r.Valeur));
        if (cree is null)
        {
            await AjouterArticleAsync(r.Valeur, 1);
            return;
        }
        ResultatsArticles.Clear();
        ResultatsArticles.Add(cree);
        ResultatSelection = cree;
        QuantiteChoisie = 1;
        ResultatsVisibles = true;
        Succes($"Article {cree.Code} créé : indiquez la quantité reçue et le prix d'achat.");
        FocusQuantite?.Invoke(this, EventArgs.Empty);
    });
    [ObservableProperty] private LigneAchatEdition? _ligneSelection;
    [ObservableProperty] private bool _termine;

    // Ligne libre d'un retour (ancienne pièce, consigne).
    [ObservableProperty] private string? _libreDesignation;
    [ObservableProperty] private decimal _librePrix;

    public event EventHandler? FocusRecherche;

    public decimal TotalDevise => Lignes.Sum(l => l.Total);
    public decimal TotalMarchandise => Math.Round(TotalDevise * (EstImport ? TauxChange : 1), 2, MidpointRounding.AwayFromZero);
    public decimal TotalFrais => Frais.Sum(f => f.Montant);
    public decimal TotalReceptions => Receptions.Where(r => r.Coche).Sum(r => r.Resume.Montant);
    public decimal? EcartFacture => EstFactureSurReceptions && MontantFacture is { } m ? m - TotalReceptions : null;
    public string TexteTotaux => EstFactureSurReceptions
        ? $"Réceptions : {TotalReceptions:#,0.00} DA" + (EcartFacture is { } e && e != 0 ? $" · écart avec la facture : {e:#,0.00} DA" : "")
        : (EstImport ? $"{TotalDevise:#,0.00} {Devise} × {TauxChange:0.####} = " : "") + $"Marchandise : {TotalMarchandise:#,0.00} DA"
          + (TotalFrais > 0 ? $" · frais d'approche : {TotalFrais:#,0.00} DA · coût total : {TotalMarchandise + TotalFrais:#,0.00} DA" : "");

    public override async Task ChargerAsync()
    {
        Devise = _saisie.Devise;
        TauxChange = _saisie.TauxChange;
        ReferenceFournisseur = _saisie.ReferenceFournisseur;
        DateEcheance = _saisie.DateEcheanceUtc?.ToLocalTime();
        DateLivraisonPrevue = _saisie.DateLivraisonPrevueUtc?.ToLocalTime();
        MontantFacture = _saisie.MontantFacture;
        Motif = _saisie.Motif ?? (Type == TypeAchat.Sortie ? TypesAchat.MotifsSortie[0] : Type == TypeAchat.Retour ? TypesAchat.MotifsRetour[0] : null);
        Note = _saisie.Note;
        if (_saisie.CommandeId is { } cid) CommandeNumero = (await _achats.LireAsync(cid))?.Numero;
        if (_saisie.FournisseurId is { } fid) await DefinirFournisseurParIdAsync(fid, rechargerLignes: false);

        Lignes.Clear();
        foreach (var l in _saisie.Lignes) await AjouterLigneSaisieAsync(l);
        Frais.Clear();
        foreach (var f in _saisie.Frais)
            Frais.Add(Abonner(new FraisEdition
            {
                Type = TypesFrais.First(t => t.Valeur == f.Type), Libelle = f.Libelle, Montant = f.Montant,
                Repartition = Repartitions.First(r => r.Valeur == f.Repartition), PayeAuFournisseur = f.PayeAuFournisseur,
            }));
        if (Type == TypeAchat.Facture && _saisie.Receptions.Count > 0) await ChargerReceptionsAsync(_saisie.Receptions);
        Rafraichir();
    }

    /// <summary>Fournisseur choisi dans le sélecteur : on le prend tel quel (pas de nouvelle recherche qui pourrait, avec beaucoup de fournisseurs, le laisser de côté).</summary>
    private async Task DefinirFournisseurAsync(FournisseurResume f, bool rechargerLignes = true)
    {
        var change = Fournisseur?.Id != f.Id;
        Fournisseur = f;
        if (change && Lignes.Count == 0 && Devise == "DA" && f.Devise != "DA") Devise = f.Devise;
        // Facture : on propose les réceptions de ce fournisseur pas encore facturées.
        if (rechargerLignes && Type == TypeAchat.Facture) await ChargerReceptionsAsync([]);
    }

    private async Task DefinirFournisseurParIdAsync(int id, bool rechargerLignes)
    {
        if (await _fournisseurs.LireResumeAsync(id) is { } f) await DefinirFournisseurAsync(f, rechargerLignes);
    }

    private async Task ChargerReceptionsAsync(IReadOnlyCollection<int> cochees)
    {
        Receptions.Clear();
        if (Fournisseur is null) return;
        foreach (var r in await _achats.ListerAsync(new FiltreAchats(TypeAchat.Reception, Fournisseur.Id, NonFacturesSeulement: true, Maximum: 1000)))
        {
            var ligne = new AchatListe(r) { Coche = cochees.Contains(r.Id) };
            ligne.PropertyChanged += (_, _) => Rafraichir();
            Receptions.Add(ligne);
        }
        Rafraichir();
    }

    partial void OnDeviseChanged(string value)
    {
        if (value == "DA") TauxChange = 1;
        Rafraichir();
    }

    partial void OnTauxChangeChanged(decimal value) => Rafraichir();
    partial void OnMontantFactureChanged(decimal? value) => Rafraichir();

    private void Rafraichir()
    {
        OnPropertyChanged(nameof(EstImport));
        OnPropertyChanged(nameof(TotalDevise));
        OnPropertyChanged(nameof(TotalMarchandise));
        OnPropertyChanged(nameof(TotalFrais));
        OnPropertyChanged(nameof(TotalReceptions));
        OnPropertyChanged(nameof(EcartFacture));
        OnPropertyChanged(nameof(TexteTotaux));
        OnPropertyChanged(nameof(EstFactureSurReceptions));
        OnPropertyChanged(nameof(AvecLignes));
        OnPropertyChanged(nameof(AvecFrais));
    }

    private T Abonner<T>(T objet) where T : ObservableObject
    {
        objet.PropertyChanged += (_, _) => Rafraichir();
        return objet;
    }

    // ---------- Lignes ----------

    // Un nouveau texte efface le choix en cours (Entrée ne peut pas reprendre l'article d'une recherche précédente) et
    // relance la recherche pendant la frappe.
    private readonly DispatcherTimer _minuterieRecherche = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private int _numeroRecherche;

    partial void OnRechercheChanged(string value)
    {
        ResultatsVisibles = false;
        if (_minuterieRecherche.Tag is null)
        {
            _minuterieRecherche.Tag = true;
            _minuterieRecherche.Tick += async (_, _) =>
            {
                _minuterieRecherche.Stop();
                await ExecuterAsync(() => ChercherAsync(false));
            };
        }
        _minuterieRecherche.Stop();
        if ((value ?? "").Trim().Length >= 2) _minuterieRecherche.Start();
    }

    /// <summary>
    /// Entrée dans la recherche : les articles trouvés s'affichent, le plus proche choisi (référence du fournisseur,
    /// puis correspondance exacte) ; Entrée encore → la quantité ; Entrée dans la quantité → la ligne est ajoutée.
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
    /// Cherche les pièces du texte tapé (référence du fournisseur d'abord) et les affiche, la plus proche choisie. Rien
    /// trouvé : la liste reste ouverte avec « Nouvel article… » ; après Entrée, la fiche du nouvel article s'ouvre.
    /// </summary>
    private async Task ChercherAsync(bool apresEntree)
    {
        if (string.IsNullOrWhiteSpace(Recherche)) return;
        var tape = Recherche;
        var numero = ++_numeroRecherche;
        var texte = tape.Trim();
        var quantite = 1m;
        var etoile = texte.IndexOf('*');
        if (etoile > 0 && decimal.TryParse(texte[..etoile].Trim(), out var q) && q > 0)
        {
            quantite = q;
            texte = texte[(etoile + 1)..].Trim();
        }
        // La référence du fournisseur (celle de son BL) d'abord.
        var parReference = Fournisseur is null ? null : await _achats.ArticleParReferenceFournisseurAsync(Fournisseur.Id, texte);
        var resultats = (await _articles.RechercherAsync(new FiltreArticles(texte, Maximum: 50))).ToList();
        if (parReference is { } id && resultats.All(r => r.Id != id)
            && (await _articles.RechercherAsync(new FiltreArticles(InclureInactifs: true, Maximum: 50_000))).FirstOrDefault(r => r.Id == id) is { } article)
            resultats.Insert(0, article);
        if (numero != _numeroRecherche || Recherche != tape) return; // le texte a changé entre-temps
        if (resultats.Count == 0)
        {
            if (!apresEntree)
            {
                // Pendant la frappe : la liste vide reste ouverte, avec le choix « Nouvel article… ».
                ResultatsArticles.Clear();
                ResultatSelection = null;
                ResultatsVisibles = true;
                return;
            }
            // Pièce inconnue : on propose de la créer ici, sans passer par l'écran Articles.
            if (PeutCreerArticle) OuvrirNouvelArticle();
            else Erreur($"Aucun article ne correspond à « {texte} ». Créez-le d'abord dans Articles.");
            return;
        }
        var cle = Normalisation.Reference(texte);
        var choisi = resultats.FirstOrDefault(r => r.Id == parReference)
            ?? resultats.FirstOrDefault(r => Normalisation.Reference(r.Code) == cle || r.CodeBarres == texte
                || r.RefOE is { } oe && Normalisation.Reference(oe) == cle)
            ?? resultats[0];
        ResultatsArticles.Clear();
        foreach (var r in resultats) ResultatsArticles.Add(r);
        ResultatSelection = choisi;
        QuantiteChoisie = quantite;
        ResultatsVisibles = true;
        Message = null;
    }

    /// <summary>Entrée ou double-clic sur un article des résultats : on passe à sa quantité.</summary>
    public void DemanderQuantite()
    {
        if (ResultatsVisibles && ResultatSelection is not null) FocusQuantite?.Invoke(this, EventArgs.Empty);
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
        await AjouterArticleAsync(article.Id, QuantiteChoisie, PeutVoirPrix ? PrixChoisi : null);
        QuantiteChoisie = 1;
    });

    [RelayCommand]
    private void FermerResultats()
    {
        ResultatsVisibles = false;
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    private async Task AjouterArticleAsync(int articleId, decimal quantite = 1, decimal? prix = null)
    {
        if (Lignes.FirstOrDefault(l => l.ArticleId == articleId && l.LigneCommandeId is null) is { } existante)
        {
            existante.Quantite += quantite;
            if (prix is { } p) existante.PrixUnitaire = p;
        }
        else await AjouterLigneSaisieAsync(new LigneAchatSaisie(articleId, quantite, prix));
        Recherche = "";
        ResultatsVisibles = false;
        Rafraichir();
        FocusRecherche?.Invoke(this, EventArgs.Empty);
    }

    private async Task AjouterLigneSaisieAsync(LigneAchatSaisie s)
    {
        if (s.ArticleId is not { } aid)
        {
            Lignes.Add(Abonner(new LigneAchatEdition
            {
                Designation = s.Designation ?? "", ReferenceFournisseur = s.ReferenceFournisseur, Quantite = s.Quantite, PrixUnitaire = s.PrixUnitaire ?? 0,
                MouvementeStock = false,
            }));
            return;
        }
        var p = await _achats.PreparerLigneAsync(aid, Fournisseur?.Id);
        if (p is null) return;
        if (!p.Actif) Erreur($"Attention : l'article {p.Code} est désactivé.");
        Lignes.Add(Abonner(new LigneAchatEdition
        {
            ArticleId = p.ArticleId, Code = p.Code, LigneCommandeId = s.LigneCommandeId, StockAvant = p.Stock, Pmp = p.Pmp, PoidsKg = s.PoidsUnitaireKg ?? p.PoidsKg ?? 0,
            Designation = s.Designation ?? p.Designation, ReferenceFournisseur = s.ReferenceFournisseur ?? p.ReferenceFournisseur,
            Emplacement = s.Emplacement ?? p.Emplacement, Quantite = s.Quantite,
            PrixUnitaire = s.PrixUnitaire ?? (Type == TypeAchat.Sortie ? p.Pmp : p.Prix), RemisePct = s.RemisePct, MouvementeStock = s.MouvementeStock,
        }));
    }

    [RelayCommand]
    private void AjouterLigneLibre()
    {
        if (string.IsNullOrWhiteSpace(LibreDesignation))
        {
            Erreur("Écrivez la désignation de l'ancienne pièce renvoyée.");
            return;
        }
        Lignes.Add(Abonner(new LigneAchatEdition { Designation = LibreDesignation.Trim(), Quantite = 1, PrixUnitaire = LibrePrix, MouvementeStock = false }));
        LibreDesignation = null;
        LibrePrix = 0;
        Rafraichir();
    }

    [RelayCommand]
    private void RetirerLigne(LigneAchatEdition? ligne)
    {
        ligne ??= LigneSelection;
        if (ligne is null) return;
        Lignes.Remove(ligne);
        Rafraichir();
    }

    [RelayCommand]
    private void AjouterFrais()
    {
        Frais.Add(Abonner(new FraisEdition { Type = TypesFrais[0], Repartition = Repartitions[0] }));
        Rafraichir();
    }

    [RelayCommand]
    private void RetirerFrais(FraisEdition? frais)
    {
        if (frais is null) return;
        Frais.Remove(frais);
        Rafraichir();
    }

    // ---------- Enregistrer, valider ----------

    private AchatSaisie Saisie() => new()
    {
        Id = _saisie.Id, Type = Type, FournisseurId = Fournisseur?.Id, ReferenceFournisseur = ReferenceFournisseur, CommandeId = _saisie.CommandeId,
        DateEcheanceUtc = DateEcheance?.Date.ToUniversalTime(), DateLivraisonPrevueUtc = DateLivraisonPrevue?.Date.ToUniversalTime(),
        Devise = Devise, TauxChange = TauxChange, MontantFacture = MontantFacture, Motif = Motif, Note = Note,
        Lignes = EstFactureSurReceptions ? [] : Lignes.Select(l => l.VersSaisie()).ToList(),
        Frais = AvecFrais ? Frais.Select(f => f.VersSaisie()).ToList() : [],
        Receptions = Receptions.Where(r => r.Coche).Select(r => r.Resume.Id).ToList(),
    };

    [RelayCommand]
    private Task EnregistrerBrouillon() => ExecuterAsync(async () =>
    {
        if (Termine) return;
        var r = await _achats.EnregistrerBrouillonAsync(Saisie());
        if (!Verifier(r, "Brouillon enregistré : retrouvez-le dans la liste (case « Brouillons »).")) return;
        _saisie.Id = r.Valeur;
    });

    [RelayCommand]
    private Task Valider() => ExecuterAsync(async () =>
    {
        if (Termine) return;
        var saisie = Saisie();
        if (Type == TypeAchat.Facture && Receptions.Count > 0 && saisie.Receptions.Count == 0 && Lignes.Count == 0)
        {
            Erreur("Cochez les réceptions que cette facture reprend.");
            return;
        }
        if (EcartFacture is { } ecart && ecart != 0
            && !Dialogues.Confirmer($"La facture reçue ({MontantFacture:#,0.00} DA) ne correspond pas aux réceptions ({TotalReceptions:#,0.00} DA) : écart de {ecart:#,0.00} DA. Valider quand même ?"))
            return;
        var question = Type switch
        {
            TypeAchat.Reception => "Valider la réception ? Le stock et le coût des pièces seront mis à jour.",
            TypeAchat.Sortie => $"Valider le bon de sortie ({Motif}) ? Le stock sera diminué.",
            TypeAchat.Retour => "Valider le retour ? Les pièces sortent du stock.",
            _ => $"Valider {TypeLibelle.ToLowerInvariant()} ?",
        };
        if (!Dialogues.Confirmer(question)) return;
        var r = await _achats.ValiderAsync(saisie);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        var detail = await _achats.LireAsync(r.Valeur);
        Termine = true;
        Renommer($"{detail?.TypeLibelle} {detail?.Numero}");
        Succes($"{detail?.TypeLibelle} {detail?.Numero} validé.");
        WeakReferenceMessenger.Default.Send(new AchatValideMessage(r.Valeur, Type));
        if (Dialogues.Confirmer($"Imprimer {detail?.TypeLibelle.ToLowerInvariant()} {detail?.Numero} ?"))
            WeakReferenceMessenger.Default.Send(new ImprimerAchatMessage(r.Valeur));
    });
}

/// <summary>Une ligne à payer, avec le montant que l'on affecte (modifiable).</summary>
public sealed partial class AchatAPayer(AchatResume document) : ObservableObject
{
    public AchatResume Document { get; } = document;
    [ObservableProperty] private bool _coche;
    [ObservableProperty] private decimal _montant;
}

/// <summary>Règlements fournisseurs (docs/03 M8) : solde, documents à payer, paiement (espèces, chèque à échéance, virement), historique.</summary>
public sealed partial class ReglementsFournisseursViewModel : ModuleViewModel, IRecipient<OuvrirReglementsFournisseurMessage>, IRecipient<AchatValideMessage>
{
    private readonly ReglementFournisseurService _reglements;
    private readonly FournisseurService _fournisseurs;

    public ReglementsFournisseursViewModel(ReglementFournisseurService reglements, FournisseurService fournisseurs, SessionUtilisateur session)
    {
        _reglements = reglements;
        _fournisseurs = fournisseurs;
        PeutPayer = session.Peut(Permissions.AchatsPayer);
        SelecteurFournisseur = new SelecteurFournisseur(fournisseurs);
        SelecteurFournisseur.Choisi += f => _ = ExecuterAsync(() => ChoisirAsync(f.Id));
        Mode = Modes[0];
        WeakReferenceMessenger.Default.Register<OuvrirReglementsFournisseurMessage>(this);
        WeakReferenceMessenger.Default.Register<AchatValideMessage>(this);
    }

    public SelecteurFournisseur SelecteurFournisseur { get; }
    public bool PeutPayer { get; }
    public IReadOnlyList<Choix<ModePaiement>> Modes { get; } = Libelles.ModesPaiement;
    public ObservableCollection<AchatAPayer> NonPayes { get; } = [];
    public ObservableCollection<ReglementFournisseurResume> Historique { get; } = [];
    public ObservableCollection<ReglementFournisseurResume> Echeancier { get; } = [];

    [ObservableProperty] private FournisseurResume? _fournisseur;
    [ObservableProperty] private decimal _solde;
    [ObservableProperty] private decimal _retoursARembourser;
    [ObservableProperty] private Choix<ModePaiement>? _mode;
    [ObservableProperty] private decimal _montant;
    [ObservableProperty] private string? _numeroCheque;
    [ObservableProperty] private string? _banque;
    [ObservableProperty] private DateTime? _echeance;
    [ObservableProperty] private string? _note;

    public bool EstCheque => Mode?.Valeur == ModePaiement.Cheque;
    partial void OnModeChanged(Choix<ModePaiement>? value) => OnPropertyChanged(nameof(EstCheque));

    public override async Task ChargerAsync()
    {
        Echeancier.Clear();
        foreach (var c in await _reglements.EcheancierAsync(DateTime.UtcNow.Date)) Echeancier.Add(c);
        if (Fournisseur is not null) await ChoisirAsync(Fournisseur.Id);
    }

    public void Receive(OuvrirReglementsFournisseurMessage message) => _ = ExecuterAsync(() => ChoisirAsync(message.FournisseurId));

    public void Receive(AchatValideMessage message)
    {
        if (Fournisseur is not null) _ = ExecuterAsync(() => ChoisirAsync(Fournisseur.Id));
    }

    private async Task ChoisirAsync(int fournisseurId)
    {
        Fournisseur = await _fournisseurs.LireResumeAsync(fournisseurId);
        if (Fournisseur is null) return;
        Solde = await _reglements.SoldeAsync(fournisseurId);
        NonPayes.Clear();
        foreach (var d in await _reglements.NonPayesAsync(fournisseurId))
        {
            var ligne = new AchatAPayer(d) { Montant = d.Reste };
            ligne.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(AchatAPayer.Coche)) Montant = NonPayes.Where(n => n.Coche).Sum(n => n.Montant);
            };
            NonPayes.Add(ligne);
        }
        RetoursARembourser = (await _reglements.RetoursNonRembourses(fournisseurId)).Sum(r => r.Reste);
        Historique.Clear();
        foreach (var r in await _reglements.ListerAsync(fournisseurId, null, null, 200)) Historique.Add(r);
    }

    [RelayCommand]
    private Task Payer() => ExecuterAsync(async () =>
    {
        if (Fournisseur is null || Mode is null)
        {
            Erreur("Choisissez d'abord le fournisseur.");
            return;
        }
        var coches = NonPayes.Where(n => n.Coche && n.Montant > 0).Select(n => (n.Document.Id, n.Montant)).ToList();
        var r = await _reglements.PayerAsync(Fournisseur.Id, new PaiementSaisie(Mode.Valeur, Montant, NumeroCheque, Banque, Echeance?.ToUniversalTime()),
            coches.Count > 0 ? coches : null);
        if (!Verifier(r, $"Paiement de {Montant:#,0.00} DA enregistré" + (coches.Count == 0 ? " (sur les documents les plus anciens)." : "."))) return;
        Montant = 0;
        NumeroCheque = Banque = Note = null;
        Echeance = null;
        await ChargerAsync();
    });

    [RelayCommand]
    private Task Rembourse() => ExecuterAsync(async () =>
    {
        if (Fournisseur is null || Mode is null) return;
        var r = await _reglements.EncaisserRemboursementAsync(Fournisseur.Id, new PaiementSaisie(Mode.Valeur, Montant, NumeroCheque, Banque, Echeance?.ToUniversalTime()));
        if (!Verifier(r, $"Remboursement de {Montant:#,0.00} DA reçu du fournisseur.")) return;
        Montant = 0;
        await ChargerAsync();
    });
}

public sealed partial class SuggestionLigne(SuggestionAchat suggestion) : ObservableObject
{
    public SuggestionAchat Suggestion { get; } = suggestion;
    [ObservableProperty] private bool _coche = suggestion.FournisseurId is not null;
    [ObservableProperty] private decimal _quantite = suggestion.QuantiteSuggeree;
}

/// <summary>Réapprovisionnement (docs/03 M1) : articles sous le minimum (déjà commandé déduit) → une commande brouillon par fournisseur.</summary>
public sealed partial class ReapprovisionnementViewModel(AchatService achats, SessionUtilisateur session) : ModuleViewModel
{
    public bool PeutCommander { get; } = session.Peut(Permissions.AchatsGerer);
    public ObservableCollection<SuggestionLigne> Suggestions { get; } = [];
    [ObservableProperty] private string _resume = "";

    public override async Task ChargerAsync()
    {
        Suggestions.Clear();
        foreach (var s in await achats.ReapprovisionnementAsync()) Suggestions.Add(new SuggestionLigne(s));
        var sansFournisseur = Suggestions.Count(s => s.Suggestion.FournisseurId is null);
        Resume = $"{Suggestions.Count} article(s) sous le stock minimum" +
                 (sansFournisseur > 0 ? $" · {sansFournisseur} sans fournisseur (ajoutez-le sur la fiche article ou fournisseur)" : "");
    }

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(ChargerAsync);

    [RelayCommand]
    private Task CreerCommandes() => ExecuterAsync(async () =>
    {
        var choix = Suggestions.Where(s => s.Coche && s.Quantite > 0 && s.Suggestion.FournisseurId is not null)
            .Select(s => (s.Suggestion.ArticleId, s.Suggestion.FournisseurId!.Value, s.Quantite)).ToList();
        var r = await achats.CreerCommandesAsync(choix);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        Succes($"{r.Valeur!.Count} commande(s) brouillon créée(s) : vérifiez-les puis validez-les dans « Commandes fournisseurs ».");
        WeakReferenceMessenger.Default.Send(new AchatValideMessage(0, TypeAchat.Commande));
        WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("commandes-fournisseurs"));
        await ChargerAsync();
    });
}
