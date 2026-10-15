using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Excel;
using TruckParts.Services.Etiquettes;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;

namespace TruckParts.App.ViewModels;

/// <summary>Historique de toutes les entrées et sorties de stock, avec filtres.</summary>
public sealed partial class MouvementsViewModel(StockService stock, IServiceProvider services) : ModuleViewModel
{
    private static readonly Choix<TypeMouvement?> TousTypes = new(null, "Tous les types");

    public IReadOnlyList<Choix<TypeMouvement?>> Types { get; } =
        [TousTypes, .. Libelles.TypesMouvement.Select(t => new Choix<TypeMouvement?>(t.Valeur, t.Libelle))];

    public ObservableCollection<MouvementResume> Lignes { get; } = [];

    [ObservableProperty] private DateTime? _du = DateTime.Today.AddDays(-30);
    [ObservableProperty] private DateTime? _au = DateTime.Today;
    [ObservableProperty] private Choix<TypeMouvement?> _type = TousTypes;
    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private MouvementResume? _selection;

    public override Task ChargerAsync() => RechercherAsync();

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(RechercherAsync);

    [RelayCommand]
    private void OuvrirArticle(MouvementResume? ligne)
    {
        ligne ??= Selection;
        if (ligne is not null) ArticlesViewModel.OuvrirFiche(services, ligne.ArticleId, ligne.ArticleCode);
    }

    private async Task RechercherAsync()
    {
        var lignes = await stock.ListerAsync(new FiltreMouvements(
            DuUtc: Du?.Date.ToUniversalTime(),
            AuUtc: Au?.Date.AddDays(1).ToUniversalTime(),
            Type: Type.Valeur,
            Texte: Texte));
        Lignes.Clear();
        foreach (var l in lignes) Lignes.Add(l);
        Message = lignes.Count == 0 ? "Aucun mouvement sur cette période." : $"{lignes.Count} mouvement(s).";
        MessageEstErreur = false;
    }
}

/// <summary>Dépôt, zones et emplacements en mode simple : création en série, contrôles, étiquettes de rayon.</summary>
public sealed partial class EmplacementsViewModel(
    EmplacementService emplacements,
    EtiquetteService etiquettes,
    SessionUtilisateur session,
    IServiceProvider services) : ModuleViewModel
{
    private static readonly ZoneResume ToutesZones = new(0, 0, "", "Toutes les zones", TypeZone.Rayonnage, true);

    public bool PeutModifier { get; } = session.Peut(Permissions.ArticlesGerer);
    public IReadOnlyList<Choix<TypeZone>> TypesZone => Libelles.TypesZone;
    public IReadOnlyList<FormatEtiquette> Formats { get; } = [FormatEtiquette.RayonPlanche, FormatEtiquette.RayonRouleau];

    public ObservableCollection<ZoneResume> Zones { get; } = [];
    public ObservableCollection<ZoneResume> ZonesFiltre { get; } = [];
    public ObservableCollection<EmplacementResume> Liste { get; } = [];
    public ObservableCollection<ArticleDansEmplacement> Contenu { get; } = [];
    public ObservableCollection<ArticleSansEmplacement> SansEmplacement { get; } = [];

    [ObservableProperty] private DepotResume? _depot;
    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private ZoneResume? _zoneFiltre;
    [ObservableProperty] private EmplacementResume? _selection;
    [ObservableProperty] private FormatEtiquette? _format;

    // Création en série
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private ZoneResume? _zoneSerie;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private string _allee = "A";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private int _traveeDe = 1;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private int _traveeA = 10;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private int? _niveauDe = 1;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private int? _niveauA = 4;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private int? _casierDe;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Apercu))] private int? _casierA;

    // Emplacement seul (SOL-04, EXT-02…)
    [ObservableProperty] private ZoneResume? _zoneSeul;
    [ObservableProperty] private string _codeSeul = "";

    // Modification de l'emplacement choisi
    [ObservableProperty] private ZoneResume? _zoneEdition;
    [ObservableProperty] private int _ordreEdition;
    [ObservableProperty] private bool _actifEdition;
    [ObservableProperty] private decimal? _poidsMaxEdition;
    [ObservableProperty] private string? _notesEdition;

    // Nouvelle zone
    [ObservableProperty] private string _codeZone = "";
    [ObservableProperty] private string _nomZone = "";
    [ObservableProperty] private Choix<TypeZone>? _typeNouvelleZone;
    [ObservableProperty] private bool _zoneVendable = true;

    /// <summary>« Cela créera 40 emplacements : A-01-1 … A-10-4 ».</summary>
    public string Apercu
    {
        get
        {
            var generation = CodesEmplacement.Generer(Allee, new Plage(TraveeDe, TraveeA), PlageOuNull(NiveauDe, NiveauA), PlageOuNull(CasierDe, CasierA));
            if (!generation.Ok) return generation.Erreur!;
            var codes = generation.Valeur!;
            return codes.Count == 1
                ? $"Cela créera 1 emplacement : {codes[0].Code}"
                : $"Cela créera {codes.Count} emplacements : {codes[0].Code}, {codes[1].Code} … {codes[^1].Code}";
        }
    }

    public override async Task ChargerAsync()
    {
        Depot = (await emplacements.ListerDepotsAsync()).FirstOrDefault();
        await ChargerZonesAsync();
        Format = Formats[0];
        TypeNouvelleZone = TypesZone[0];
        await RechargerAsync(null);
    }

    partial void OnSelectionChanged(EmplacementResume? value)
    {
        Contenu.Clear();
        if (value is null) return;
        ZoneEdition = Zones.FirstOrDefault(z => z.Id == value.ZoneId);
        OrdreEdition = value.OrdreParcours;
        ActifEdition = value.Actif;
        PoidsMaxEdition = value.PoidsMax;
        NotesEdition = value.Notes;
        _ = ExecuterAsync(async () =>
        {
            foreach (var a in await emplacements.ContenuAsync(value.Id)) Contenu.Add(a);
        });
    }

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(() => RechargerAsync(Selection?.Id));

    [RelayCommand]
    private Task CreerSerie() => ExecuterAsync(async () =>
    {
        if (Depot is null || ZoneSerie is null)
        {
            Erreur("Choisissez la zone.");
            return;
        }
        var resultat = await emplacements.CreerSerieAsync(Depot.Id, ZoneSerie.Id, Allee, new Plage(TraveeDe, TraveeA),
            PlageOuNull(NiveauDe, NiveauA), PlageOuNull(CasierDe, CasierA));
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        var bilan = resultat.Valeur!;
        Succes(bilan.DejaExistants == 0
            ? $"{bilan.Crees} emplacement(s) créé(s)."
            : $"{bilan.Crees} emplacement(s) créé(s), {bilan.DejaExistants} existaient déjà.");
        Texte = CodesEmplacement.Normaliser(Allee);
        await RechargerAsync(null);
    });

    [RelayCommand]
    private Task CreerSeul() => ExecuterAsync(async () =>
    {
        if (Depot is null || ZoneSeul is null)
        {
            Erreur("Choisissez la zone.");
            return;
        }
        var resultat = await emplacements.CreerAsync(Depot.Id, ZoneSeul.Id, CodeSeul);
        if (!Verifier(resultat, $"Emplacement {CodesEmplacement.Normaliser(CodeSeul)} créé.")) return;
        CodeSeul = "";
        await RechargerAsync(resultat.Valeur);
    });

    [RelayCommand]
    private Task EnregistrerEmplacement() => ExecuterAsync(async () =>
    {
        if (Selection is not { } choisi || ZoneEdition is null) return;
        if (Verifier(await emplacements.ModifierAsync(choisi.Id, ZoneEdition.Id, OrdreEdition, ActifEdition, PoidsMaxEdition, NotesEdition),
                $"Emplacement {choisi.Code} enregistré."))
            await RechargerAsync(choisi.Id);
    });

    [RelayCommand]
    private Task CreerZone() => ExecuterAsync(async () =>
    {
        if (Depot is null || TypeNouvelleZone is null) return;
        var resultat = await emplacements.CreerZoneAsync(Depot.Id, CodeZone, NomZone, TypeNouvelleZone.Valeur, ZoneVendable);
        if (!Verifier(resultat, "Zone créée.")) return;
        CodeZone = NomZone = "";
        await ChargerZonesAsync();
    });

    [RelayCommand]
    private Task Controler() => ExecuterAsync(async () =>
    {
        SansEmplacement.Clear();
        foreach (var a in await emplacements.ArticlesSansEmplacementAsync()) SansEmplacement.Add(a);
        Succes(SansEmplacement.Count == 0
            ? "Tous les articles actifs ont un emplacement principal."
            : $"{SansEmplacement.Count} article(s) actif(s) sans emplacement principal.");
    });

    [RelayCommand]
    private void OuvrirArticle(object? ligne)
    {
        switch (ligne)
        {
            case ArticleSansEmplacement a: ArticlesViewModel.OuvrirFiche(services, a.Id, a.Code); break;
            case ArticleDansEmplacement a: ArticlesViewModel.OuvrirFiche(services, a.Id, a.Code); break;
        }
    }

    [RelayCommand]
    private Task ImprimerListe() => ExecuterAsync(async () =>
    {
        var actifs = Liste.Where(e => e.Actif).Select(e => e.Id).ToList();
        if (actifs.Count == 0)
        {
            Erreur("La liste ne contient aucun emplacement actif à imprimer.");
            return;
        }
        if (actifs.Count > 300 && !Dialogues.Confirmer($"Imprimer {actifs.Count} étiquettes de rayon ?")) return;
        ImpressionEtiquettes.ApercuEmplacements(await etiquettes.EmplacementsAsync(actifs), Format ?? Formats[0]);
    });

    private async Task ChargerZonesAsync()
    {
        var zones = await emplacements.ListerZonesAsync(Depot?.Id);
        Zones.Clear();
        foreach (var z in zones) Zones.Add(z);
        ZonesFiltre.Clear();
        ZonesFiltre.Add(ToutesZones);
        foreach (var z in zones) ZonesFiltre.Add(z);
        ZoneFiltre = ToutesZones;
        ZoneSerie = zones.FirstOrDefault(z => z.Type == TypeZone.Rayonnage);
        ZoneSeul = zones.FirstOrDefault(z => z.Type == TypeZone.Sol);
    }

    private async Task RechargerAsync(int? selection)
    {
        var liste = await emplacements.ListerAsync(Depot?.Id, ZoneFiltre is { Id: > 0 } z ? z.Id : null, Texte);
        Liste.Clear();
        foreach (var e in liste) Liste.Add(e);
        Selection = Liste.FirstOrDefault(e => e.Id == selection);
    }

    private static Plage? PlageOuNull(int? de, int? a) => de is null && a is null ? null : new Plage(de ?? a!.Value, a ?? de!.Value);
}

public sealed partial class LigneEtiquette(ArticleResultat article, int nombre) : ObservableObject
{
    public ArticleResultat Article { get; } = article;
    [ObservableProperty] private int _nombre = nombre;
}

/// <summary>Préparation et impression des étiquettes articles et des étiquettes de rayon.</summary>
public sealed partial class EtiquettesViewModel(
    ArticleService articles,
    EmplacementService emplacements,
    EtiquetteService etiquettes) : ModuleViewModel
{
    public IReadOnlyList<FormatEtiquette> FormatsArticles { get; } = [FormatEtiquette.ArticlePlanche, FormatEtiquette.ArticleRouleau];
    public IReadOnlyList<FormatEtiquette> FormatsRayons { get; } = [FormatEtiquette.RayonPlanche, FormatEtiquette.RayonRouleau];

    public ObservableCollection<ArticleResultat> Resultats { get; } = [];
    public ObservableCollection<LigneEtiquette> AImprimer { get; } = [];

    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private ArticleResultat? _resultatSelection;
    [ObservableProperty] private FormatEtiquette? _formatArticle;
    [ObservableProperty] private bool _avecPrix;
    [ObservableProperty] private bool _nombreSelonStock;
    [ObservableProperty] private string _duCode = "";
    [ObservableProperty] private string _auCode = "";
    [ObservableProperty] private FormatEtiquette? _formatRayon;

    public override Task ChargerAsync()
    {
        FormatArticle = FormatsArticles[0];
        FormatRayon = FormatsRayons[0];
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(async () =>
    {
        Resultats.Clear();
        foreach (var r in await articles.RechercherAsync(new FiltreArticles(Texte, Maximum: 100))) Resultats.Add(r);
        ResultatSelection = Resultats.FirstOrDefault();
    });

    [RelayCommand]
    private void Ajouter(ArticleResultat? article)
    {
        article ??= ResultatSelection;
        if (article is null) return;
        var nombre = NombreSelonStock ? Math.Max(1, (int)Math.Ceiling(article.Stock)) : 1;
        if (AImprimer.FirstOrDefault(l => l.Article.Id == article.Id) is { } existante) existante.Nombre += nombre;
        else AImprimer.Add(new LigneEtiquette(article, nombre));
    }

    [RelayCommand]
    private void AjouterTout()
    {
        foreach (var r in Resultats) Ajouter(r);
    }

    [RelayCommand]
    private void Retirer(LigneEtiquette? ligne)
    {
        if (ligne is not null) AImprimer.Remove(ligne);
    }

    [RelayCommand]
    private void Vider() => AImprimer.Clear();

    [RelayCommand]
    private Task ImprimerArticles() => ExecuterAsync(async () =>
    {
        var demandes = AImprimer.Where(l => l.Nombre > 0).Select(l => (l.Article.Id, l.Nombre)).ToList();
        if (demandes.Count == 0)
        {
            Erreur("Ajoutez d'abord des articles à la liste.");
            return;
        }
        ImpressionEtiquettes.ApercuArticles(await etiquettes.ArticlesAsync(demandes), FormatArticle ?? FormatsArticles[0], AvecPrix);
    });

    [RelayCommand]
    private Task ImprimerRayons() => ExecuterAsync(async () =>
    {
        var du = CodesEmplacement.Normaliser(DuCode);
        var au = CodesEmplacement.Normaliser(string.IsNullOrWhiteSpace(AuCode) ? DuCode : AuCode);
        if (du.Length == 0)
        {
            Erreur("Indiquez le premier code (ex. A-01-1-01) et le dernier (ex. A-10-4-10).");
            return;
        }
        var ids = (await emplacements.ListerAsync(inclureInactifs: false))
            .Where(e => string.CompareOrdinal(e.Code, du) >= 0 && string.CompareOrdinal(e.Code, au) <= 0)
            .Select(e => e.Id).ToList();
        if (ids.Count == 0)
        {
            Erreur($"Aucun emplacement actif entre {du} et {au}.");
            return;
        }
        Succes($"{ids.Count} étiquette(s) de rayon.");
        ImpressionEtiquettes.ApercuEmplacements(await etiquettes.EmplacementsAsync(ids), FormatRayon ?? FormatsRayons[0]);
    });
}

/// <summary>Import de la liste d'articles depuis Excel : modèle, aperçu ligne par ligne, puis import.</summary>
public sealed partial class ImportArticlesViewModel(ImportArticlesService import) : ModuleViewModel
{
    public ObservableCollection<LigneImport> Lignes { get; } = [];

    [ObservableProperty] private ApercuImport? _apercu;
    [ObservableProperty] private bool _erreursSeulement;
    [ObservableProperty] private bool _mettreAJourExistants;
    [ObservableProperty] private string _bilan = "";

    public bool AApercu => Apercu is not null;
    public string ColonnesTexte => Apercu is null ? "" :
        $"Colonnes reconnues : {string.Join(", ", Apercu.ColonnesReconnues.Select(Libelle))}" +
        (Apercu.ColonnesIgnorees.Count > 0 ? $"\nColonnes ignorées : {string.Join(", ", Apercu.ColonnesIgnorees)}" : "");
    public string Resume => Apercu is null ? "" :
        $"{Apercu.Lignes.Count} ligne(s) : {Apercu.Nouveaux} nouvel(s) article(s), {Apercu.Existants} déjà connu(s), {Apercu.EnErreur} en erreur (non importée(s)).";

    partial void OnApercuChanged(ApercuImport? value)
    {
        OnPropertyChanged(nameof(AApercu));
        OnPropertyChanged(nameof(ColonnesTexte));
        OnPropertyChanged(nameof(Resume));
        RemplirLignes();
    }

    partial void OnErreursSeulementChanged(bool value) => RemplirLignes();

    [RelayCommand]
    private void TelechargerModele()
    {
        var chemin = Dialogues.ChoisirDestination("Enregistrer le modèle Excel", Dialogues.FiltreExcel, "Modele_import_articles.xlsx");
        if (chemin is null) return;
        try
        {
            ImportArticlesService.CreerModele(chemin);
            Succes($"Modèle enregistré : {chemin}. Remplissez-le (une ligne par article), puis choisissez-le ci-dessous.");
        }
        catch (IOException ex)
        {
            Erreur($"Impossible d'enregistrer le modèle (est-il ouvert dans Excel ?) : {ex.Message}");
        }
    }

    [RelayCommand]
    private Task ChoisirFichier() => ExecuterAsync(async () =>
    {
        var chemin = Dialogues.ChoisirFichier("Fichier Excel des articles", Dialogues.FiltreExcel);
        if (chemin is null) return;
        Bilan = "";
        var resultat = await import.AnalyserAsync(chemin);
        if (!resultat.Ok)
        {
            Apercu = null;
            Erreur(resultat.Erreur!);
            return;
        }
        Apercu = resultat.Valeur;
        Succes("Fichier lu. Vérifiez l'aperçu, puis cliquez sur « Importer ».");
    });

    [RelayCommand]
    private Task Importer() => ExecuterAsync(async () =>
    {
        if (Apercu is not { } apercu) return;
        var nombre = apercu.Nouveaux + (MettreAJourExistants ? apercu.Existants : 0);
        if (!Dialogues.Confirmer($"Importer {nombre} article(s) ? Le stock du fichier sera enregistré comme mouvement de stock.")) return;
        var resultat = await import.ImporterAsync(apercu, MettreAJourExistants);
        if (!resultat.Ok)
        {
            Erreur(resultat.Erreur!);
            return;
        }
        var b = resultat.Valeur!;
        Bilan = $"{b.Crees} article(s) créé(s), {b.MisAJour} mis à jour, {b.Ignores} ligne(s) ignorée(s).\n" +
                $"{b.MouvementsStock} mouvement(s) de stock, {b.FamillesCreees} famille(s), {b.MarquesCreees} marque(s) et {b.EmplacementsCrees} emplacement(s) créés.";
        Succes("Import terminé.");
        Apercu = null;
        WeakReferenceMessenger.Default.Send(new ArticleEnregistreMessage(0));
    });

    private void RemplirLignes()
    {
        Lignes.Clear();
        if (Apercu is null) return;
        foreach (var l in Apercu.Lignes.Where(l => !ErreursSeulement || !l.Valide).Take(5000)) Lignes.Add(l);
    }

    private static string Libelle(string cle) =>
        ImportArticlesService.Colonnes.FirstOrDefault(c => c.Cle == cle)?.EnTete ?? cle;
}
