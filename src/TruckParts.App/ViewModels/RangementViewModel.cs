using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;

namespace TruckParts.App.ViewModels;

/// <summary>Une case du plan à l'écran, avec sa couleur (vide, rangée, surchargée, trouvée par la recherche).</summary>
public sealed record CaseAffichee(CasePlan Case, bool Trouvee)
{
    public string Etat => Trouvee ? "Trouvee" : Case.Surchargee ? "Surchargee" : Case.Vide ? "Vide" : "Utilisee";
    public string Info => $"Travée {Case.Travee} : {Case.Articles} article(s), {Case.Quantite:0.###} pièce(s)\n{string.Join(", ", Case.Codes)}";
}

public sealed record AlleeAffichee(string Allee, IReadOnlyList<CaseAffichee> Cases);

public sealed record ContenuAffiche(string Emplacement, string Code, string Designation, decimal Quantite);

/// <summary>
/// Plan et rangement (docs/09 §3–§7) : plan du magasin avec recherche, contenu d'une travée, transferts entre
/// emplacements (mode détaillé), contrôles, suggestions de placement, réglages (mode simple / détaillé).
/// </summary>
public sealed partial class RangementViewModel(RangementService rangement, StockService stock, ArticleService articles, SessionUtilisateur session) : ModuleViewModel
{
    public bool PeutTransferer { get; } = session.Peut(Permissions.InventaireGerer);
    public bool PeutRegler { get; } = session.Peut(Permissions.ParametresModifier);

    public ObservableCollection<AlleeAffichee> Plan { get; } = [];
    public ObservableCollection<ContenuAffiche> Contenu { get; } = [];
    public ObservableCollection<QuantiteEmplacement> Quantites { get; } = [];
    public ObservableCollection<ControleRangement> Controles { get; } = [];
    public ObservableCollection<SuggestionRangement> Suggestions { get; } = [];

    [ObservableProperty] private string? _recherche;
    [ObservableProperty] private CaseAffichee? _caseChoisie;
    [ObservableProperty] private ReglagesStock _reglages = new();
    [ObservableProperty] private bool _modeDetaille;

    // Transfert
    [ObservableProperty] private string? _codeArticle;
    [ObservableProperty] private ArticleResultat? _article;
    [ObservableProperty] private string? _source;
    [ObservableProperty] private string? _destination;
    [ObservableProperty] private decimal _quantite = 1;

    public override async Task ChargerAsync()
    {
        Reglages = await rangement.ReglagesAsync();
        ModeDetaille = Reglages.ModeDetaille;
        await ChargerPlanAsync();
        Controles.Clear();
        foreach (var c in await rangement.ControlesAsync()) Controles.Add(c);
        Suggestions.Clear();
        foreach (var s in await rangement.SuggestionsAsync()) Suggestions.Add(s);
    }

    private async Task ChargerPlanAsync()
    {
        var (plan, trouves) = await rangement.PlanAsync(Recherche);
        Plan.Clear();
        foreach (var a in plan)
            Plan.Add(new AlleeAffichee(a.Allee, a.Travees.Select(c => new CaseAffichee(c, c.Codes.Any(trouves.Contains))).ToList()));
        if (!string.IsNullOrWhiteSpace(Recherche))
            Message = trouves.Count == 0 ? $"« {Recherche} » n'est rangé dans aucune allée." : $"« {Recherche} » est en {string.Join(", ", trouves)}.";
    }

    [RelayCommand]
    private Task Chercher() => ExecuterAsync(ChargerPlanAsync);

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(ChargerAsync);

    [RelayCommand]
    private Task ChoisirCase(CaseAffichee? c) => ExecuterAsync(async () =>
    {
        CaseChoisie = c;
        Contenu.Clear();
        if (c is null) return;
        foreach (var x in await rangement.ContenuCaseAsync(c.Case.Allee, c.Case.Travee)) Contenu.Add(new ContenuAffiche(x.Emplacement, x.Code, x.Designation, x.Quantite));
    });

    [RelayCommand]
    private Task ChercherArticle() => ExecuterAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(CodeArticle)) return;
        var trouves = await articles.RechercherAsync(new FiltreArticles(CodeArticle, Maximum: 5));
        Article = trouves.FirstOrDefault();
        await ChargerQuantitesAsync();
        if (Article is null) Erreur($"Aucun article ne correspond à « {CodeArticle} ».");
    });

    private async Task ChargerQuantitesAsync()
    {
        Quantites.Clear();
        if (Article is null) return;
        foreach (var q in await rangement.QuantitesAsync(Article.Id)) Quantites.Add(q);
        Source = Quantites.FirstOrDefault(q => q.Quantite > 0)?.Code;
    }

    [RelayCommand]
    private Task Transferer() => ExecuterAsync(async () =>
    {
        if (Article is null || string.IsNullOrWhiteSpace(Source) || string.IsNullOrWhiteSpace(Destination))
        {
            Erreur("Choisissez l'article, l'emplacement de départ et celui d'arrivée.");
            return;
        }
        if (!Verifier(await stock.TransfererAsync(Article.Id, Source, Destination, Quantite), $"{Quantite:0.###} × {Article.Code} : {Source} → {Destination.ToUpperInvariant()}.")) return;
        await ChargerQuantitesAsync();
        await ChargerPlanAsync();
    });

    [RelayCommand]
    private Task EnregistrerReglages() => ExecuterAsync(async () =>
    {
        var passage = ModeDetaille && !Reglages.ModeDetaille;
        if (passage && !Dialogues.Confirmer("Passer en mode détaillé ? Le stock de chaque article sera posé à son emplacement principal (ou en réception REC s'il n'en a pas). Ensuite, chaque déplacement se fait par un transfert."))
            return;
        Reglages.ModeDetaille = ModeDetaille;
        if (Verifier(await rangement.DefinirReglagesAsync(Reglages), ModeDetaille ? "Mode détaillé : les quantités sont suivies par emplacement." : "Réglages enregistrés."))
            await ChargerAsync();
    });
}
