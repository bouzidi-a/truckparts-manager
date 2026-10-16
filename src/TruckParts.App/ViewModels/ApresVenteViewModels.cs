using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Securite;
using TruckParts.Services.Ventes;

namespace TruckParts.App.ViewModels;

public sealed record ImprimerGarantieMessage(int CertificatId);

public sealed record ImprimerRelanceMessage(int RelanceId);

/// <summary>Certificats de garantie (docs/08 §3.12) : recherche par n° de série, client, article ; réimpression ; conditions par défaut.</summary>
public sealed partial class GarantiesViewModel(GarantieService garanties, ParametresService parametres, SessionUtilisateur session, TimeProvider horloge) : ModuleViewModel
{
    public bool PeutModifierTextes { get; } = session.Peut(Permissions.ModelesModifier);
    public ObservableCollection<CertificatDetail> Liste { get; } = [];

    [ObservableProperty] private string? _texte;
    [ObservableProperty] private CertificatDetail? _selection;
    [ObservableProperty] private ReglagesApresVente _reglages = new();

    public string EtatSelection => Selection is null ? "" : Selection.EnCours(horloge.GetUtcNow().UtcDateTime) ? "Garantie en cours" : "Garantie terminée";
    partial void OnSelectionChanged(CertificatDetail? value) => OnPropertyChanged(nameof(EtatSelection));

    public override async Task ChargerAsync()
    {
        Reglages = await parametres.LireAsync<ReglagesApresVente>(ClesParametres.ApresVente);
        await RechercherAsync();
    }

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(RechercherAsync);

    private async Task RechercherAsync()
    {
        Liste.Clear();
        foreach (var c in await garanties.RechercherAsync(Texte)) Liste.Add(c);
    }

    [RelayCommand]
    private void Imprimer()
    {
        if (Selection is { } c) WeakReferenceMessenger.Default.Send(new ImprimerGarantieMessage(c.Id));
    }

    [RelayCommand]
    private Task EnregistrerConditions() => ExecuterAsync(async () =>
        Verifier(await parametres.EnregistrerAsync(ClesParametres.ApresVente, Reglages), "Conditions enregistrées : elles s'appliquent aux prochains certificats."));
}

/// <summary>Lettres de relance (docs/08 §3.15) : clients en retard, niveau proposé, lettre imprimée et gardée dans l'historique ; textes des 3 lettres.</summary>
public sealed partial class RelancesViewModel(RelanceService relances, ParametresService parametres, SessionUtilisateur session) : ModuleViewModel
{
    public bool PeutModifierTextes { get; } = session.Peut(Permissions.ModelesModifier);
    public IReadOnlyList<Choix<int>> Niveaux { get; } = [new(1, "1 — Rappel amical"), new(2, "2 — Relance ferme"), new(3, "3 — Mise en demeure")];

    public ObservableCollection<ClientEchu> Echus { get; } = [];
    public ObservableCollection<RelanceResume> Historique { get; } = [];

    [ObservableProperty] private ClientEchu? _selection;
    [ObservableProperty] private Choix<int>? _niveau;
    [ObservableProperty] private RelanceResume? _relanceChoisie;
    [ObservableProperty] private ReglagesApresVente _reglages = new();
    [ObservableProperty] private string _resume = "";

    public override async Task ChargerAsync()
    {
        Reglages = await parametres.LireAsync<ReglagesApresVente>(ClesParametres.ApresVente);
        var id = Selection?.ClientId;
        Echus.Clear();
        foreach (var e in await relances.EchusAsync()) Echus.Add(e);
        Selection = Echus.FirstOrDefault(e => e.ClientId == id) ?? Echus.FirstOrDefault();
        Historique.Clear();
        foreach (var h in await relances.HistoriqueAsync()) Historique.Add(h);
        Resume = $"{Echus.Count} client(s) en retard · {Echus.Sum(e => e.MontantEchu):#,0.00} DA échus";
    }

    partial void OnSelectionChanged(ClientEchu? value) => Niveau = value is null ? null : Niveaux.First(n => n.Valeur == value.NiveauPropose);

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(ChargerAsync);

    [RelayCommand]
    private Task Relancer() => ExecuterAsync(async () =>
    {
        if (Selection is null || Niveau is null) return;
        if (Selection.RelanceRecente && !Dialogues.Confirmer($"{Selection.Nom} a déjà été relancé le {DateUtcVersLocale.Formater(Selection.DerniereRelanceUtc!.Value)[..10]}. Relancer quand même ?"))
            return;
        var r = await relances.RelancerAsync(Selection.ClientId, Niveau.Valeur);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        Succes($"{Niveau.Libelle} pour {Selection.Nom} : la lettre s'ouvre pour impression.");
        WeakReferenceMessenger.Default.Send(new ImprimerRelanceMessage(r.Valeur!.Relance.Id));
        await ChargerAsync();
    });

    [RelayCommand]
    private void Reimprimer()
    {
        if (RelanceChoisie is { } r) WeakReferenceMessenger.Default.Send(new ImprimerRelanceMessage(r.Id));
    }

    [RelayCommand]
    private Task EnregistrerTextes() => ExecuterAsync(async () =>
        Verifier(await parametres.EnregistrerAsync(ClesParametres.ApresVente, Reglages), "Textes des lettres enregistrés."));
}
