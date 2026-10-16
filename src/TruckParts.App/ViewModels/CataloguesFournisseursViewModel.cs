using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Services.Achats;
using TruckParts.Services.Securite;
using TruckParts.Services.Tiers;

namespace TruckParts.App.ViewModels;

/// <summary>
/// Catalogues des fournisseurs : importer leur liste de prix Excel (rapprochée de nos articles), comparer leurs offres
/// pour une pièce, voir les catalogues importés et les articles dont la marge devient trop faible.
/// </summary>
public sealed partial class CataloguesFournisseursViewModel(
    TarifsFournisseursService tarifs, FournisseurService fournisseurs, SessionUtilisateur session, IServiceProvider services) : ModuleViewModel
{
    public bool PeutImporter { get; } = session.Peut(Permissions.AchatsGerer) && session.Peut(Permissions.PrixAchatVoir);
    public bool VoitPrix { get; } = session.Peut(Permissions.PrixAchatVoir);

    public ObservableCollection<FournisseurResume> Fournisseurs { get; } = [];
    public ObservableCollection<LigneTarifImport> Lignes { get; } = [];
    public ObservableCollection<OffreFournisseur> Offres { get; } = [];
    public ObservableCollection<TarifResume> Catalogues { get; } = [];
    public ObservableCollection<AlerteMarge> Alertes { get; } = [];
    public IReadOnlyList<string> Filtres { get; } = ["Tout", "Nouveaux", "Déjà dans notre catalogue", "Hausses de prix", "Plusieurs articles", "Erreurs"];

    [ObservableProperty] private FournisseurResume? _fournisseur;
    [ObservableProperty] private decimal _tauxChange = 1;
    [ObservableProperty] private ApercuTarif? _apercu;
    [ObservableProperty] private string _filtre = "Tout";
    [ObservableProperty] private bool _mettreAJourPrix = true;
    [ObservableProperty] private bool _creerLiens = true;
    [ObservableProperty] private decimal _coefficient;
    [ObservableProperty] private string _bilan = "";
    [ObservableProperty] private string? _recherche;
    [ObservableProperty] private OffreFournisseur? _offre;
    [ObservableProperty] private decimal _margeMinimum = 20;

    public bool EnDevise => Fournisseur is { Devise: not "DA" };
    public bool AApercu => Apercu is not null;
    public string Resume => Apercu is not { } a ? "" :
        $"{a.Lignes.Count} ligne(s) : {a.Rapprochees} rapprochée(s) de nos articles, {a.Nouvelles} nouvelle(s), {a.Hausses} hausse(s) de prix, {a.EnErreur} en erreur." +
        (a.ColonnesIgnorees.Count > 0 ? $"\nColonnes ignorées : {string.Join(", ", a.ColonnesIgnorees)}" : "");

    partial void OnFournisseurChanged(FournisseurResume? value)
    {
        OnPropertyChanged(nameof(EnDevise));
        Apercu = null;
        if (value is { Devise: "DA" }) TauxChange = 1;
    }

    partial void OnApercuChanged(ApercuTarif? value)
    {
        OnPropertyChanged(nameof(AApercu));
        OnPropertyChanged(nameof(Resume));
        Remplir();
    }

    partial void OnFiltreChanged(string value) => Remplir();

    private void Remplir()
    {
        Lignes.Clear();
        if (Apercu is null) return;
        foreach (var l in Apercu.Lignes.Where(l => Filtre switch
                 {
                     "Nouveaux" => l.Valide && l.Correspondance == Correspondance.Nouvelle,
                     "Déjà dans notre catalogue" => l.Valide && l.ArticleId is not null,
                     "Hausses de prix" => l.Valide && l.Evolution > 0,
                     "Plusieurs articles" => l.Valide && l.Correspondance == Correspondance.Ambigue,
                     "Erreurs" => !l.Valide,
                     _ => true,
                 }).Take(5_000))
            Lignes.Add(l);
    }

    public override async Task ChargerAsync()
    {
        var choisi = Fournisseur?.Id;
        Fournisseurs.Clear();
        foreach (var f in await fournisseurs.RechercherAsync(new FiltreFournisseurs(Maximum: 1_000))) Fournisseurs.Add(f);
        Fournisseur = Fournisseurs.FirstOrDefault(f => f.Id == choisi);
        Catalogues.Clear();
        foreach (var c in await tarifs.ListerAsync()) Catalogues.Add(c);
        await AlertesAsync();
    }

    private async Task AlertesAsync()
    {
        Alertes.Clear();
        foreach (var a in await tarifs.AlertesMargeAsync(MargeMinimum)) Alertes.Add(a);
    }

    [RelayCommand]
    private Task ActualiserAlertes() => ExecuterAsync(AlertesAsync);

    [RelayCommand]
    private void TelechargerModele()
    {
        var chemin = Dialogues.ChoisirDestination("Enregistrer le modèle Excel", Dialogues.FiltreExcel, "Modele_catalogue_fournisseur.xlsx");
        if (chemin is null) return;
        try
        {
            TarifsFournisseursService.CreerModele(chemin);
            Succes($"Modèle enregistré : {chemin}. La plupart des fichiers de fournisseurs se lisent tels quels (Référence, Désignation, Prix…).");
        }
        catch (IOException ex)
        {
            Erreur($"Impossible d'enregistrer le modèle (est-il ouvert dans Excel ?) : {ex.Message}");
        }
    }

    [RelayCommand]
    private Task ChoisirFichier() => ExecuterAsync(async () =>
    {
        if (Fournisseur is null)
        {
            Erreur("Choisissez d'abord le fournisseur du catalogue.");
            return;
        }
        var chemin = Dialogues.ChoisirFichier($"Catalogue de {Fournisseur.Nom}", Dialogues.FiltreExcel);
        if (chemin is null) return;
        Bilan = "";
        var r = await tarifs.AnalyserAsync(Fournisseur.Id, chemin, TauxChange);
        if (!r.Ok)
        {
            Apercu = null;
            Erreur(r.Erreur!);
            return;
        }
        Apercu = r.Valeur;
        Succes("Fichier lu. Cochez les nouvelles pièces à créer dans notre catalogue (aucune par défaut), puis « Enregistrer le catalogue ».");
    });

    [RelayCommand]
    private void CocherNouveaux()
    {
        if (Apercu is null) return;
        foreach (var l in Lignes.Where(l => l.Valide && l.Correspondance == Correspondance.Nouvelle)) l.Creer = true;
        Remplir();
    }

    [RelayCommand]
    private Task Appliquer() => ExecuterAsync(async () =>
    {
        if (Apercu is not { } a) return;
        var aCreer = a.Lignes.Count(l => l.Valide && l.Creer && l.Correspondance == Correspondance.Nouvelle);
        if (!Dialogues.Confirmer($"Enregistrer le catalogue de {a.FournisseurNom} ({a.Valides} lignes) ?\n\n" +
                                 (MettreAJourPrix ? "Les derniers prix de ce fournisseur seront mis à jour sur nos articles liés.\n" : "") +
                                 (aCreer > 0 ? $"{aCreer} nouvel(s) article(s) seront créés (sans stock).\n" : "") +
                                 "Le catalogue précédent de ce fournisseur est remplacé. Le PMP et les prix de vente ne changent pas."))
            return;
        var r = await tarifs.AppliquerAsync(a, new OptionsTarif(MettreAJourPrix, CreerLiens, Coefficient));
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        var b = r.Valeur!;
        Bilan = $"{b.Lignes} ligne(s) enregistrée(s) · {b.PrixMisAJour} prix mis à jour · {b.LiensCrees} lien(s) créé(s) · {b.ArticlesCrees} article(s) créé(s).";
        Succes("Catalogue enregistré. Regardez l'onglet « Marges à surveiller » : des prix d'achat ont pu monter.");
        Apercu = null;
        await ChargerAsync();
        if (b.ArticlesCrees > 0) WeakReferenceMessenger.Default.Send(new ArticleEnregistreMessage(0));
    });

    [RelayCommand]
    private Task Comparer() => ExecuterAsync(async () =>
    {
        Offres.Clear();
        foreach (var o in await tarifs.OffresAsync(Recherche ?? "")) Offres.Add(o);
        Offre = Offres.FirstOrDefault();
        if (Offres.Count == 0) Erreur($"Aucun fournisseur ne propose « {Recherche} » dans les catalogues importés.");
        else Succes($"{Offres.Count} offre(s), de la moins chère à la plus chère (en DA).");
    });

    [RelayCommand]
    private void OuvrirArticle(object? parametre)
    {
        var id = parametre switch
        {
            OffreFournisseur o => o.ArticleId,
            AlerteMarge a => a.ArticleId,
            LigneTarifImport l => l.ArticleId,
            _ => Offre?.ArticleId,
        };
        if (id is { } articleId) ArticlesViewModel.OuvrirFiche(services, articleId, null);
    }
}
