using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Impression;
using TruckParts.Services.Rapports;

namespace TruckParts.App.ViewModels;

/// <summary>Une ligne de rapport à l'écran : les valeurs déjà écrites en français.</summary>
public sealed record LigneRapportAffichee(IReadOnlyList<string> Valeurs, bool EstTotal);

/// <summary>Raccourci de période (aujourd'hui, ce mois, le mois dernier…).</summary>
public sealed record PeriodeRapide(string Libelle, Func<DateTime, (DateTime Du, DateTime Au)> Calcul)
{
    public override string ToString() => Libelle;
}

/// <summary>Rapports (docs/03 M9) : choisir un rapport et une période, voir le tableau, l'exporter en Excel ou l'imprimer (PDF).</summary>
public sealed partial class RapportsViewModel(RapportService rapports, ParametresService parametres, ServiceImpression impression) : ModuleViewModel
{
    public IReadOnlyList<RapportInfo> Catalogue { get; } = RapportService.Catalogue;
    public IReadOnlyList<PeriodeRapide> Periodes { get; } =
    [
        new("Aujourd'hui", j => (j, j)),
        new("Cette semaine", j => (j.AddDays(-(((int)j.DayOfWeek + 6) % 7)), j)),
        new("Ce mois", j => (new DateTime(j.Year, j.Month, 1), j)),
        new("Le mois dernier", j => (new DateTime(j.Year, j.Month, 1).AddMonths(-1), new DateTime(j.Year, j.Month, 1).AddDays(-1))),
        new("Les 3 derniers mois", j => (new DateTime(j.Year, j.Month, 1).AddMonths(-2), j)),
        new("Cette année", j => (new DateTime(j.Year, 1, 1), j)),
        new("L'année dernière", j => (new DateTime(j.Year - 1, 1, 1), new DateTime(j.Year - 1, 12, 31))),
    ];
    public IReadOnlyList<int> MoisDormant { get; } = [3, 6, 12, 24];

    public ObservableCollection<LigneRapportAffichee> Lignes { get; } = [];

    [ObservableProperty] private RapportInfo? _rapportChoisi;
    [ObservableProperty] private DateTime? _du = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
    [ObservableProperty] private DateTime? _au = DateTime.Today;
    [ObservableProperty] private int _mois = 6;
    [ObservableProperty] private string? _texte;
    [ObservableProperty] private TableauRapport? _resultat;

    public bool AvecPeriode => RapportChoisi?.AvecPeriode ?? true;
    public bool EstDormant => RapportChoisi?.Type == TypeRapport.StockDormant;
    public bool EstPrix => RapportChoisi?.Type == TypeRapport.EvolutionPrixAchat;

    /// <summary>Les colonnes changent d'un rapport à l'autre : la vue reconstruit sa grille.</summary>
    public event EventHandler? ColonnesChangees;

    public override Task ChargerAsync()
    {
        RapportChoisi ??= Catalogue[0];
        return CalculerAsync();
    }

    partial void OnRapportChoisiChanged(RapportInfo? value)
    {
        OnPropertyChanged(nameof(AvecPeriode));
        OnPropertyChanged(nameof(EstDormant));
        OnPropertyChanged(nameof(EstPrix));
        _ = ExecuterAsync(CalculerAsync);
    }

    [RelayCommand]
    private Task Calculer() => ExecuterAsync(CalculerAsync);

    [RelayCommand]
    private Task ChoisirPeriode(PeriodeRapide? periode) => ExecuterAsync(async () =>
    {
        if (periode is null) return;
        var (du, au) = periode.Calcul(DateTime.Today);
        Du = du;
        Au = au;
        await CalculerAsync();
    });

    private async Task CalculerAsync()
    {
        if (RapportChoisi is null) return;
        var filtre = new FiltreRapport(Du?.Date.ToUniversalTime(), Au?.Date.AddDays(1).ToUniversalTime(), Mois, Texte);
        var r = await rapports.CalculerAsync(RapportChoisi.Type, filtre);
        Lignes.Clear();
        if (!r.Ok)
        {
            Resultat = null;
            ColonnesChangees?.Invoke(this, EventArgs.Empty);
            Erreur(r.Erreur!);
            return;
        }
        Resultat = r.Valeur!;
        foreach (var l in Resultat.Lignes) Lignes.Add(Afficher(l, false));
        if (Resultat.Total is { } t) Lignes.Add(Afficher(t, true));
        ColonnesChangees?.Invoke(this, EventArgs.Empty);
        Message = Resultat.Lignes.Count == 0 ? "Rien sur cette période." : null;
    }

    private LigneRapportAffichee Afficher(IReadOnlyList<object?> valeurs, bool total) =>
        new(Resultat!.Colonnes.Select((c, i) => i < valeurs.Count ? ExportRapport.Texte(valeurs[i], c.Format) : "").ToList(), total);

    [RelayCommand]
    private Task Exporter() => ExecuterAsync(async () =>
    {
        if (Resultat is null) return;
        var nom = string.Concat($"{Resultat.Titre} {DateTime.Today:yyyy-MM-dd}".Split(System.IO.Path.GetInvalidFileNameChars())) + ".xlsx";
        var chemin = Dialogues.ChoisirDestination("Exporter le rapport en Excel", Dialogues.FiltreExcel, nom);
        if (chemin is null) return;
        var societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        ExportRapport.VersExcel(Resultat, chemin, societe.RaisonSociale);
        Succes($"Rapport exporté : {chemin}");
    });

    /// <summary>Aperçu A4 (plusieurs pages si besoin) ; « Enregistrer en PDF » pour l'envoyer au comptable.</summary>
    [RelayCommand]
    private Task Imprimer() => ExecuterAsync(async () =>
    {
        if (Resultat is null) return;
        var contexte = await impression.ContexteAsync();
        var (modele, donnees) = ExportRapport.PourImpression(Resultat, contexte.Societe);
        var choix = new ChoixApercu(Resultat.Titre, new ModelePourImpression(0, Resultat.Titre, modele));
        ApercuA4.Afficher(Resultat.Titre, [choix], 0, (c, imprimante) => impression.Construire(c.Modele.Contenu, donnees, imprimante, null), contexte.Modele.ImprimanteA4);
    });
}
