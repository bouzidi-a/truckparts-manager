using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Securite;
using TruckParts.Services.Tiers;

namespace TruckParts.App.ViewModels;

/// <summary>Un client ou un fournisseur a été créé ou modifié : les listes ouvertes se mettent à jour.</summary>
public sealed record TiersEnregistreMessage(bool EstClient);

public sealed partial class LigneTarif(TypeClient type, Choix<NiveauPrix> niveau, decimal remise) : ObservableObject
{
    public TypeClient Type { get; } = type;
    public string TypeLibelle => Libelles.Client(Type);
    [ObservableProperty] private Choix<NiveauPrix> _niveau = niveau;
    [ObservableProperty] private decimal _remisePct = remise;
}

/// <summary>Liste des clients (F4) avec recherche par nom, téléphone, immatriculation, code ou NIF ; tarifs par type.</summary>
public sealed partial class ClientsViewModel : ModuleViewModel, IRecipient<TiersEnregistreMessage>
{
    private static readonly Choix<TypeClient?> TousTypes = new(null, "Tous les types");

    private readonly ClientService _clients;
    private readonly IServiceProvider _services;
    private readonly DispatcherTimer _minuterie = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private int _numero;

    public ClientsViewModel(ClientService clients, SessionUtilisateur session, IServiceProvider services)
    {
        _clients = clients;
        _services = services;
        PeutCreer = session.Peut(Permissions.TiersGerer);
        PeutConditions = session.Peut(Permissions.TiersConditions);
        _minuterie.Tick += async (_, _) =>
        {
            _minuterie.Stop();
            await ExecuterAsync(RechercherAsync);
        };
        WeakReferenceMessenger.Default.Register(this);
    }

    public bool PeutCreer { get; }
    public bool PeutConditions { get; }
    public bool PeutImporter => PeutCreer && PeutConditions;

    public IReadOnlyList<Choix<TypeClient?>> Types { get; } =
        [TousTypes, .. Libelles.TypesClient.Select(t => new Choix<TypeClient?>(t.Valeur, t.Libelle))];
    public IReadOnlyList<Choix<NiveauPrix>> Niveaux => Libelles.NiveauxPrix;

    public ObservableCollection<ClientResume> Liste { get; } = [];
    public ObservableCollection<LigneTarif> Tarifs { get; } = [];

    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private Choix<TypeClient?> _type = TousTypes;
    [ObservableProperty] private bool _bloquesSeulement;
    [ObservableProperty] private bool _avecSoldeSeulement;
    [ObservableProperty] private bool _inclureInactifs;
    [ObservableProperty] private ClientResume? _selection;
    [ObservableProperty] private string _resume = "";

    public override async Task ChargerAsync()
    {
        await RechercherAsync();
        await ChargerTarifsAsync();
    }

    public void Receive(TiersEnregistreMessage message)
    {
        if (message.EstClient) _ = ExecuterAsync(RechercherAsync);
    }

    partial void OnTexteChanged(string value) => Relancer();
    partial void OnTypeChanged(Choix<TypeClient?> value) => Relancer();
    partial void OnBloquesSeulementChanged(bool value) => Relancer();
    partial void OnAvecSoldeSeulementChanged(bool value) => Relancer();
    partial void OnInclureInactifsChanged(bool value) => Relancer();

    [RelayCommand]
    private void Ouvrir(ClientResume? client)
    {
        client ??= Selection;
        if (client is not null) OuvrirFiche(_services, client.Id, client.Code);
    }

    [RelayCommand]
    private void Nouveau() => OuvrirFiche(_services, null, null);

    [RelayCommand]
    private void Importer() => WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("import-tiers"));

    [RelayCommand]
    private Task EnregistrerTarifs() => ExecuterAsync(async () =>
    {
        var tarifs = new TarifsClients
        {
            Types = Tarifs.Select(t => new TarifTypeClient { Type = t.Type, NiveauPrix = t.Niveau.Valeur, RemisePct = t.RemisePct }).ToList(),
        };
        Verifier(await _clients.EnregistrerTarifsAsync(tarifs),
            "Tarifs enregistrés. Ils s'appliquent aux nouveaux clients ; les clients existants gardent leurs conditions.");
    });

    public static void OuvrirFiche(IServiceProvider services, int? id, string? code)
    {
        var fiche = services.GetRequiredService<FicheClientViewModel>();
        fiche.Preparer(id, code);
        WeakReferenceMessenger.Default.Send(new OuvrirOngletMessage(fiche));
    }

    private void Relancer()
    {
        _minuterie.Stop();
        _minuterie.Start();
    }

    private async Task ChargerTarifsAsync()
    {
        var tarifs = await _clients.LireTarifsAsync();
        Tarifs.Clear();
        foreach (var type in Enum.GetValues<TypeClient>())
        {
            var t = tarifs.Pour(type);
            Tarifs.Add(new LigneTarif(type, Niveaux.First(n => n.Valeur == t.NiveauPrix), t.RemisePct));
        }
    }

    private async Task RechercherAsync()
    {
        var numero = ++_numero;
        var liste = await _clients.RechercherAsync(new FiltreClients(Texte, Type.Valeur, BloquesSeulement, AvecSoldeSeulement, InclureInactifs));
        if (numero != _numero) return;
        Liste.Clear();
        foreach (var c in liste) Liste.Add(c);
        Selection = Liste.FirstOrDefault();
        Resume = $"{liste.Count} client(s). Total des soldes affichés : {liste.Sum(c => c.Solde):#,0.00} DA";
    }
}

public sealed partial class LigneVehicule(int? modeleId, string? modeleNom, string? immat, string? vin, string? parc, int? annee, string? moteur, string? notes)
    : ObservableObject
{
    public int? ModeleId { get; } = modeleId;
    public string ModeleNom { get; } = modeleNom ?? "(modèle non précisé)";
    [ObservableProperty] private string? _immatriculation = immat;
    [ObservableProperty] private string? _vin = vin;
    [ObservableProperty] private string? _numeroParc = parc;
    [ObservableProperty] private int? _annee = annee;
    [ObservableProperty] private string? _moteur = moteur;
    [ObservableProperty] private string? _notes = notes;
}

/// <summary>Fiche client : Identité, Conditions, Parc véhicules, Favoris, Situation.</summary>
public sealed partial class FicheClientViewModel(
    ClientService clients,
    ArticleService articles,
    ReferentielService referentiels,
    SessionUtilisateur session,
    IServiceProvider services) : ModuleViewModel
{
    private int? _id;

    public bool PeutModifier { get; } = session.Peut(Permissions.TiersGerer);
    public bool PeutConditions { get; } = session.Peut(Permissions.TiersConditions);
    public bool EstNouveau => _id is null;

    public IReadOnlyList<Choix<TypeClient>> Types => Libelles.TypesClient;
    public IReadOnlyList<Choix<NiveauPrix>> Niveaux => Libelles.NiveauxPrix;
    public ObservableCollection<ModeleResume> Modeles { get; } = [];
    public ObservableCollection<LigneVehicule> Vehicules { get; } = [];
    public ObservableCollection<FavoriSaisie> Favoris { get; } = [];

    [ObservableProperty] private string _codeClient = "";
    [ObservableProperty] private Choix<TypeClient>? _type;
    [ObservableProperty] private string _nom = "";
    [ObservableProperty] private string? _formeJuridique;
    [ObservableProperty] private string? _activite;
    [ObservableProperty] private string? _contact;
    [ObservableProperty] private string? _telephone;
    [ObservableProperty] private string? _telephone2;
    [ObservableProperty] private string? _email;
    [ObservableProperty] private string? _adresse;
    [ObservableProperty] private string? _ville;
    [ObservableProperty] private string? _rc;
    [ObservableProperty] private string? _nif;
    [ObservableProperty] private string? _nis;
    [ObservableProperty] private string? _ai;
    [ObservableProperty] private string? _notes;
    [ObservableProperty] private bool _actif = true;
    [ObservableProperty] private bool _estComptoir;
    [ObservableProperty] private string _dates = "";

    [ObservableProperty] private Choix<NiveauPrix>? _niveauPrix;
    [ObservableProperty] private decimal _remisePct;
    [ObservableProperty] private decimal _plafondCredit;
    [ObservableProperty] private int _delaiPaiementJours;
    [ObservableProperty] private bool _bloque;
    [ObservableProperty] private decimal _soldeInitial;
    [ObservableProperty] private decimal _solde;

    [ObservableProperty] private ModeleResume? _modeleAAjouter;
    [ObservableProperty] private string? _immatriculationAAjouter;
    [ObservableProperty] private string? _favoriAAjouter;

    public void Preparer(int? id, string? code)
    {
        _id = id;
        Initialiser(new ModuleDefinition(
            id is null ? $"client-nouveau-{Guid.NewGuid():N}" : $"client-{id}",
            id is null ? "Nouveau client" : $"Client {code}",
            "", "3", "Fiche client"));
    }

    public override async Task ChargerAsync()
    {
        Modeles.Clear();
        foreach (var m in await referentiels.ListerModelesAsync()) Modeles.Add(m);
        if (_id is null)
        {
            Type = Types[0];
            await AppliquerConditionsDuTypeAsync();
            return;
        }
        await RelireAsync(_id.Value);
    }

    partial void OnTypeChanged(Choix<TypeClient>? value)
    {
        // Nouveau client : les conditions suivent le type choisi (Tarifs par type de client).
        if (_id is null && value is not null) _ = ExecuterAsync(AppliquerConditionsDuTypeAsync);
    }

    private async Task AppliquerConditionsDuTypeAsync()
    {
        if (Type is null) return;
        var tarif = await clients.ConditionsParDefautAsync(Type.Valeur);
        NiveauPrix = Niveaux.First(n => n.Valeur == tarif.NiveauPrix);
        RemisePct = tarif.RemisePct;
    }

    private async Task RelireAsync(int id)
    {
        var c = await clients.LireAsync(id);
        if (c is null)
        {
            Erreur("Ce client n'existe plus.");
            return;
        }
        CodeClient = c.Code;
        Type = Types.First(t => t.Valeur == c.Type);
        Nom = c.Nom;
        FormeJuridique = c.FormeJuridique;
        Activite = c.Activite;
        Contact = c.Contact;
        Telephone = c.Telephone;
        Telephone2 = c.Telephone2;
        Email = c.Email;
        Adresse = c.Adresse;
        Ville = c.Ville;
        Rc = c.Rc;
        Nif = c.Nif;
        Nis = c.Nis;
        Ai = c.Ai;
        Notes = c.Notes;
        Actif = c.Actif;
        EstComptoir = c.EstComptoir;
        NiveauPrix = Niveaux.First(n => n.Valeur == c.NiveauPrix);
        RemisePct = c.RemisePct;
        PlafondCredit = c.PlafondCredit;
        DelaiPaiementJours = c.DelaiPaiementJours;
        Bloque = c.Bloque;
        SoldeInitial = c.SoldeInitial;
        Solde = c.Solde;
        Dates = $"Créé le {DateUtcVersLocale.Formater(c.CreeLeUtc!.Value)} · modifié le {DateUtcVersLocale.Formater(c.ModifieLeUtc!.Value)}";
        Vehicules.Clear();
        foreach (var v in c.Vehicules)
            Vehicules.Add(new LigneVehicule(v.ModeleVehiculeId, v.ModeleNom, v.Immatriculation, v.Vin, v.NumeroParc, v.Annee, v.Moteur, v.Notes));
        Favoris.Clear();
        foreach (var f in c.Favoris) Favoris.Add(f);
    }

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        var fiche = new ClientFiche
        {
            Id = _id, Code = CodeClient, Type = Type?.Valeur ?? TypeClient.Particulier, Nom = Nom, FormeJuridique = FormeJuridique,
            Activite = Activite, Contact = Contact, Telephone = Telephone, Telephone2 = Telephone2, Email = Email, Adresse = Adresse,
            Ville = Ville, Rc = Rc, Nif = Nif, Nis = Nis, Ai = Ai, Notes = Notes, Actif = Actif,
            NiveauPrix = NiveauPrix?.Valeur ?? Domain.Entities.NiveauPrix.Detail, RemisePct = RemisePct, PlafondCredit = PlafondCredit,
            DelaiPaiementJours = DelaiPaiementJours, Bloque = Bloque, SoldeInitial = SoldeInitial,
            Vehicules = Vehicules.Select(v => new VehiculeSaisie(v.ModeleId, v.Immatriculation, v.Vin, v.NumeroParc, v.Annee, v.Moteur, v.Notes)).ToList(),
            Favoris = Favoris.Select(f => new FavoriSaisie(f.ArticleId)).ToList(),
        };
        var resultat = await clients.EnregistrerAsync(fiche);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur ?? "Enregistrement impossible.");
            return;
        }
        var etaitNouveau = _id is null;
        _id = resultat.Valeur;
        await RelireAsync(resultat.Valeur);
        Renommer($"Client {CodeClient}");
        OnPropertyChanged(nameof(EstNouveau));
        Succes(etaitNouveau ? $"Client {CodeClient} créé." : "Modifications enregistrées.");
        WeakReferenceMessenger.Default.Send(new TiersEnregistreMessage(true));
    });

    [RelayCommand]
    private void AjouterVehicule()
    {
        if (ModeleAAjouter is null && string.IsNullOrWhiteSpace(ImmatriculationAAjouter))
        {
            Erreur("Choisissez le modèle ou saisissez l'immatriculation du camion.");
            return;
        }
        Vehicules.Add(new LigneVehicule(ModeleAAjouter?.Id, ModeleAAjouter is null ? null : $"{ModeleAAjouter.MarqueNom} {ModeleAAjouter.Nom}",
            ImmatriculationAAjouter?.Trim().ToUpperInvariant(), null, null, null, ModeleAAjouter?.Moteur, null));
        ModeleAAjouter = null;
        ImmatriculationAAjouter = "";
        Message = null;
    }

    [RelayCommand]
    private void RetirerVehicule(LigneVehicule? ligne)
    {
        if (ligne is not null) Vehicules.Remove(ligne);
    }

    [RelayCommand]
    private Task AjouterFavori() => ExecuterAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(FavoriAAjouter)) return;
        var trouve = (await articles.RechercherAsync(new FiltreArticles(FavoriAAjouter, Maximum: 1))).FirstOrDefault();
        if (trouve is null)
        {
            Erreur($"Aucun article ne correspond à « {FavoriAAjouter} ».");
            return;
        }
        if (Favoris.All(f => f.ArticleId != trouve.Id))
            Favoris.Add(new FavoriSaisie(trouve.Id, trouve.Code, trouve.Designation, trouve.Stock, trouve.PrixDetail));
        FavoriAAjouter = "";
        Succes($"{trouve.Code} ajouté aux favoris. Cliquez sur « Enregistrer » pour garder.");
    });

    [RelayCommand]
    private void RetirerFavori(FavoriSaisie? favori)
    {
        if (favori is not null) Favoris.Remove(favori);
    }

    [RelayCommand]
    private void OuvrirFavori(FavoriSaisie? favori)
    {
        if (favori is not null) ArticlesViewModel.OuvrirFiche(services, favori.ArticleId, favori.Code);
    }
}

/// <summary>Liste des fournisseurs (F5).</summary>
public sealed partial class FournisseursViewModel : ModuleViewModel, IRecipient<TiersEnregistreMessage>
{
    private readonly FournisseurService _fournisseurs;
    private readonly IServiceProvider _services;
    private readonly DispatcherTimer _minuterie = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private int _numero;

    public FournisseursViewModel(FournisseurService fournisseurs, SessionUtilisateur session, IServiceProvider services)
    {
        _fournisseurs = fournisseurs;
        _services = services;
        PeutCreer = session.Peut(Permissions.TiersGerer);
        PeutImporter = PeutCreer && session.Peut(Permissions.TiersConditions);
        _minuterie.Tick += async (_, _) =>
        {
            _minuterie.Stop();
            await ExecuterAsync(RechercherAsync);
        };
        WeakReferenceMessenger.Default.Register(this);
    }

    public bool PeutCreer { get; }
    public bool PeutImporter { get; }
    public ObservableCollection<FournisseurResume> Liste { get; } = [];

    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private bool _importSeulement;
    [ObservableProperty] private bool _inclureInactifs;
    [ObservableProperty] private FournisseurResume? _selection;
    [ObservableProperty] private string _resume = "";

    public override Task ChargerAsync() => RechercherAsync();

    public void Receive(TiersEnregistreMessage message)
    {
        if (!message.EstClient) _ = ExecuterAsync(RechercherAsync);
    }

    partial void OnTexteChanged(string value) => Relancer();
    partial void OnImportSeulementChanged(bool value) => Relancer();
    partial void OnInclureInactifsChanged(bool value) => Relancer();

    [RelayCommand]
    private void Ouvrir(FournisseurResume? fournisseur)
    {
        fournisseur ??= Selection;
        if (fournisseur is not null) OuvrirFiche(_services, fournisseur.Id, fournisseur.Code);
    }

    [RelayCommand]
    private void Nouveau() => OuvrirFiche(_services, null, null);

    [RelayCommand]
    private void Importer() => WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("import-tiers"));

    public static void OuvrirFiche(IServiceProvider services, int? id, string? code)
    {
        var fiche = services.GetRequiredService<FicheFournisseurViewModel>();
        fiche.Preparer(id, code);
        WeakReferenceMessenger.Default.Send(new OuvrirOngletMessage(fiche));
    }

    private void Relancer()
    {
        _minuterie.Stop();
        _minuterie.Start();
    }

    private async Task RechercherAsync()
    {
        var numero = ++_numero;
        var liste = await _fournisseurs.RechercherAsync(new FiltreFournisseurs(Texte, ImportSeulement, InclureInactifs));
        if (numero != _numero) return;
        Liste.Clear();
        foreach (var f in liste) Liste.Add(f);
        Selection = Liste.FirstOrDefault();
        Resume = $"{liste.Count} fournisseur(s). Total dû (soldes affichés) : {liste.Sum(f => f.Solde):#,0.00} DA";
    }
}

/// <summary>Fiche fournisseur : Identité, Conditions et solde, Articles fournis.</summary>
public sealed partial class FicheFournisseurViewModel(
    FournisseurService fournisseurs,
    ArticleService articles,
    SessionUtilisateur session,
    IServiceProvider services) : ModuleViewModel
{
    private int? _id;

    public bool PeutModifier { get; } = session.Peut(Permissions.TiersGerer);
    public bool PeutModifierSolde { get; } = session.Peut(Permissions.TiersConditions);
    public bool PeutVoirAchats { get; } = session.Peut(Permissions.PrixAchatVoir);
    public bool EstNouveau => _id is null;
    public bool PeutGererArticles => PeutModifier && !EstNouveau;

    public ObservableCollection<ArticleFourni> ArticlesFournis { get; } = [];

    [ObservableProperty] private string _codeFournisseur = "";
    [ObservableProperty] private string _nom = "";
    [ObservableProperty] private string? _contact;
    [ObservableProperty] private string? _telephone;
    [ObservableProperty] private string? _telephone2;
    [ObservableProperty] private string? _email;
    [ObservableProperty] private string? _adresse;
    [ObservableProperty] private string? _ville;
    [ObservableProperty] private string _pays = "Algérie";
    [ObservableProperty] private bool _estImport;
    [ObservableProperty] private string _devise = "DA";
    [ObservableProperty] private int _delaiLivraisonJours;
    [ObservableProperty] private string? _conditionsPaiement;
    [ObservableProperty] private string? _rc;
    [ObservableProperty] private string? _nif;
    [ObservableProperty] private string? _nis;
    [ObservableProperty] private string? _ai;
    [ObservableProperty] private string? _rib;
    [ObservableProperty] private decimal _soldeInitial;
    [ObservableProperty] private decimal _solde;
    [ObservableProperty] private string? _notes;
    [ObservableProperty] private bool _actif = true;
    [ObservableProperty] private string _dates = "";

    // Ajout d'un article fourni
    [ObservableProperty] private string? _articleAAjouter;
    [ObservableProperty] private string? _referenceAAjouter;
    [ObservableProperty] private decimal? _prixAAjouter;
    [ObservableProperty] private int? _delaiAAjouter;
    [ObservableProperty] private bool _prefereAAjouter;
    [ObservableProperty] private ArticleFourni? _articleSelection;

    public void Preparer(int? id, string? code)
    {
        _id = id;
        Initialiser(new ModuleDefinition(
            id is null ? $"fournisseur-nouveau-{Guid.NewGuid():N}" : $"fournisseur-{id}",
            id is null ? "Nouveau fournisseur" : $"Fournisseur {code}",
            "", "3", "Fiche fournisseur"));
    }

    public override async Task ChargerAsync()
    {
        if (_id is { } id) await RelireAsync(id);
    }

    partial void OnArticleSelectionChanged(ArticleFourni? value)
    {
        if (value is null) return;
        ArticleAAjouter = value.ArticleCode;
        ReferenceAAjouter = value.ReferenceFournisseur;
        PrixAAjouter = value.DernierPrix;
        DelaiAAjouter = value.DelaiJours;
        PrefereAAjouter = value.Prefere;
    }

    private async Task RelireAsync(int id)
    {
        var f = await fournisseurs.LireAsync(id);
        if (f is null)
        {
            Erreur("Ce fournisseur n'existe plus.");
            return;
        }
        CodeFournisseur = f.Code;
        Nom = f.Nom;
        Contact = f.Contact;
        Telephone = f.Telephone;
        Telephone2 = f.Telephone2;
        Email = f.Email;
        Adresse = f.Adresse;
        Ville = f.Ville;
        Pays = f.Pays;
        EstImport = f.EstImport;
        Devise = f.Devise;
        DelaiLivraisonJours = f.DelaiLivraisonJours;
        ConditionsPaiement = f.ConditionsPaiement;
        Rc = f.Rc;
        Nif = f.Nif;
        Nis = f.Nis;
        Ai = f.Ai;
        Rib = f.Rib;
        SoldeInitial = f.SoldeInitial;
        Solde = f.Solde;
        Notes = f.Notes;
        Actif = f.Actif;
        Dates = $"Créé le {DateUtcVersLocale.Formater(f.CreeLeUtc!.Value)} · modifié le {DateUtcVersLocale.Formater(f.ModifieLeUtc!.Value)}";
        await ChargerArticlesAsync(id);
    }

    private async Task ChargerArticlesAsync(int id)
    {
        ArticlesFournis.Clear();
        foreach (var a in await fournisseurs.ArticlesDuFournisseurAsync(id)) ArticlesFournis.Add(a);
    }

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        var resultat = await fournisseurs.EnregistrerAsync(new FournisseurFiche
        {
            Id = _id, Code = CodeFournisseur, Nom = Nom, Contact = Contact, Telephone = Telephone, Telephone2 = Telephone2, Email = Email,
            Adresse = Adresse, Ville = Ville, Pays = Pays, EstImport = EstImport, Devise = Devise, DelaiLivraisonJours = DelaiLivraisonJours,
            ConditionsPaiement = ConditionsPaiement, Rc = Rc, Nif = Nif, Nis = Nis, Ai = Ai, Rib = Rib, SoldeInitial = SoldeInitial,
            Notes = Notes, Actif = Actif,
        });
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur ?? "Enregistrement impossible.");
            return;
        }
        var etaitNouveau = _id is null;
        _id = resultat.Valeur;
        await RelireAsync(resultat.Valeur);
        Renommer($"Fournisseur {CodeFournisseur}");
        OnPropertyChanged(nameof(EstNouveau));
        OnPropertyChanged(nameof(PeutGererArticles));
        Succes(etaitNouveau ? $"Fournisseur {CodeFournisseur} créé." : "Modifications enregistrées.");
        WeakReferenceMessenger.Default.Send(new TiersEnregistreMessage(false));
    });

    [RelayCommand]
    private Task EnregistrerArticle() => ExecuterAsync(async () =>
    {
        if (_id is not { } id || string.IsNullOrWhiteSpace(ArticleAAjouter)) return;
        var trouve = (await articles.RechercherAsync(new FiltreArticles(ArticleAAjouter, Maximum: 1))).FirstOrDefault();
        if (trouve is null)
        {
            Erreur($"Aucun article ne correspond à « {ArticleAAjouter} ».");
            return;
        }
        if (!Verifier(await fournisseurs.EnregistrerArticleAsync(id, trouve.Id, ReferenceAAjouter, PrixAAjouter, DelaiAAjouter, PrefereAAjouter),
                $"{trouve.Code} enregistré chez ce fournisseur.")) return;
        ArticleAAjouter = ReferenceAAjouter = null;
        PrixAAjouter = null;
        DelaiAAjouter = null;
        PrefereAAjouter = false;
        await ChargerArticlesAsync(id);
    });

    [RelayCommand]
    private Task RetirerArticle(ArticleFourni? ligne) => ExecuterAsync(async () =>
    {
        ligne ??= ArticleSelection;
        if (ligne is null || _id is not { } id) return;
        if (!Dialogues.Confirmer($"Retirer {ligne.ArticleCode} des articles de ce fournisseur ?")) return;
        if (Verifier(await fournisseurs.RetirerArticleAsync(id, ligne.ArticleId), "Article retiré.")) await ChargerArticlesAsync(id);
    });

    [RelayCommand]
    private void OuvrirArticle(ArticleFourni? ligne)
    {
        ligne ??= ArticleSelection;
        if (ligne is not null) ArticlesViewModel.OuvrirFiche(services, ligne.ArticleId, ligne.ArticleCode);
    }
}

/// <summary>Import Excel des clients ou des fournisseurs, avec leurs soldes initiaux.</summary>
public sealed partial class ImportTiersViewModel(ImportTiersService import) : ModuleViewModel
{
    public IReadOnlyList<Choix<TypeTiers>> Types { get; } =
        [new(TypeTiers.Clients, "Clients"), new(TypeTiers.Fournisseurs, "Fournisseurs")];

    public ObservableCollection<LigneTiers> Lignes { get; } = [];

    [ObservableProperty] private Choix<TypeTiers>? _type;
    [ObservableProperty] private ApercuTiers? _apercu;
    [ObservableProperty] private bool _erreursSeulement;
    [ObservableProperty] private bool _mettreAJourExistants;
    [ObservableProperty] private string _bilan = "";

    public bool AApercu => Apercu is not null;
    public string Resume => Apercu is null ? "" :
        $"{Apercu.Lignes.Count} ligne(s) : {Apercu.Nouveaux} nouveau(x), {Apercu.Existants} déjà connu(s), {Apercu.EnErreur} en erreur (non importée(s)). " +
        $"Total des soldes initiaux : {Apercu.TotalSoldes:#,0.00} DA";
    public string ColonnesTexte => Apercu is null ? "" :
        $"Colonnes reconnues : {string.Join(", ", Apercu.ColonnesReconnues.Select(c => ImportTiersService.Colonnes(Apercu.Type).First(x => x.Cle == c).EnTete))}" +
        (Apercu.ColonnesIgnorees.Count > 0 ? $"\nColonnes ignorées : {string.Join(", ", Apercu.ColonnesIgnorees)}" : "");

    public override Task ChargerAsync()
    {
        Type = Types[0];
        return Task.CompletedTask;
    }

    partial void OnTypeChanged(Choix<TypeTiers>? value) => Apercu = null;

    partial void OnApercuChanged(ApercuTiers? value)
    {
        OnPropertyChanged(nameof(AApercu));
        OnPropertyChanged(nameof(Resume));
        OnPropertyChanged(nameof(ColonnesTexte));
        RemplirLignes();
    }

    partial void OnErreursSeulementChanged(bool value) => RemplirLignes();

    [RelayCommand]
    private void TelechargerModele()
    {
        var type = Type?.Valeur ?? TypeTiers.Clients;
        var chemin = Dialogues.ChoisirDestination("Enregistrer le modèle Excel", Dialogues.FiltreExcel, $"Modele_import_{type.ToString().ToLowerInvariant()}.xlsx");
        if (chemin is null) return;
        try
        {
            ImportTiersService.CreerModele(chemin, type);
            Succes($"Modèle enregistré : {chemin}.");
        }
        catch (IOException ex)
        {
            Erreur($"Impossible d'enregistrer le modèle (est-il ouvert dans Excel ?) : {ex.Message}");
        }
    }

    [RelayCommand]
    private Task ChoisirFichier() => ExecuterAsync(async () =>
    {
        var chemin = Dialogues.ChoisirFichier($"Fichier Excel des {Type?.Libelle.ToLowerInvariant()}", Dialogues.FiltreExcel);
        if (chemin is null) return;
        Bilan = "";
        var resultat = await import.AnalyserAsync(chemin, Type?.Valeur ?? TypeTiers.Clients);
        if (!resultat.Ok)
        {
            Apercu = null;
            Erreur(resultat.Erreur!);
            return;
        }
        Apercu = resultat.Valeur;
        Succes("Fichier lu. Vérifiez l'aperçu (surtout les soldes), puis cliquez sur « Importer ».");
    });

    [RelayCommand]
    private Task Importer() => ExecuterAsync(async () =>
    {
        if (Apercu is not { } apercu) return;
        var nombre = apercu.Nouveaux + (MettreAJourExistants ? apercu.Existants : 0);
        if (!Dialogues.Confirmer($"Importer {nombre} {Type?.Libelle.ToLowerInvariant()} avec leurs soldes initiaux ?")) return;
        var resultat = await import.ImporterAsync(apercu, MettreAJourExistants);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        var b = resultat.Valeur!;
        Bilan = $"{b.Crees} créé(s), {b.MisAJour} mis à jour, {b.Ignores} ligne(s) ignorée(s).";
        Succes("Import terminé.");
        Apercu = null;
        WeakReferenceMessenger.Default.Send(new TiersEnregistreMessage(apercu.Type == TypeTiers.Clients));
    });

    private void RemplirLignes()
    {
        Lignes.Clear();
        if (Apercu is null) return;
        foreach (var l in Apercu.Lignes.Where(l => !ErreursSeulement || !l.Valide).Take(5000)) Lignes.Add(l);
    }
}
