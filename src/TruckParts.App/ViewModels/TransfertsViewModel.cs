using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;

namespace TruckParts.App.ViewModels;

public sealed record ImprimerTransfertMessage(int BonId);

public sealed partial class LigneTransfertEdition(ArticleDansDepot article) : ObservableObject
{
    public int ArticleId { get; } = article.ArticleId;
    public string Code { get; } = article.Code;
    public string Designation { get; } = article.Designation;
    public decimal Disponible { get; } = article.Quantite;

    [ObservableProperty] private decimal _quantite = Math.Min(1, article.Quantite);

    /// <summary>Emplacement d'arrivée ; vide = là où l'article est déjà rangé dans le dépôt d'arrivée, sinon sa réception.</summary>
    [ObservableProperty] private string? _destination;
}

/// <summary>Bons de transfert entre dépôts (docs/08 §3.20) et création des dépôts.</summary>
public sealed partial class TransfertsViewModel(TransfertService transferts, EmplacementService emplacements, SessionUtilisateur session) : ModuleViewModel
{
    public bool PeutTransferer { get; } = session.Peut(Permissions.InventaireGerer);
    public bool PeutGererDepots { get; } = session.Peut(Permissions.ArticlesGerer);

    public ObservableCollection<DepotResume> Depots { get; } = [];
    public ObservableCollection<BonTransfertResume> Liste { get; } = [];
    public ObservableCollection<ArticleDansDepot> Trouves { get; } = [];
    public ObservableCollection<LigneTransfertEdition> Lignes { get; } = [];

    [ObservableProperty] private bool _modeDetaille;
    [ObservableProperty] private DepotResume? _depotSource;
    [ObservableProperty] private DepotResume? _depotDestination;
    [ObservableProperty] private string? _recherche;
    [ObservableProperty] private ArticleDansDepot? _trouve;
    [ObservableProperty] private string? _transporteur;
    [ObservableProperty] private string? _note;
    [ObservableProperty] private BonTransfertResume? _selection;
    [ObservableProperty] private string? _codeDepot;
    [ObservableProperty] private string? _nomDepot;
    [ObservableProperty] private string? _adresseDepot;

    public bool UnSeulDepot => Depots.Count < 2;
    public string TexteLignes => Lignes.Count == 0 ? "Aucune pièce : cherchez dans le dépôt de départ puis « Ajouter »." : $"{Lignes.Count} ligne(s) · {Lignes.Sum(l => l.Quantite):0.###} pièce(s)";

    public override async Task ChargerAsync()
    {
        ModeDetaille = await transferts.ModeDetailleAsync();
        var source = DepotSource?.Id;
        var destination = DepotDestination?.Id;
        Depots.Clear();
        foreach (var d in await emplacements.ListerDepotsAsync()) Depots.Add(d);
        DepotSource = Depots.FirstOrDefault(d => d.Id == source) ?? Depots.FirstOrDefault();
        DepotDestination = Depots.FirstOrDefault(d => d.Id == destination) ?? Depots.FirstOrDefault(d => d != DepotSource);
        OnPropertyChanged(nameof(UnSeulDepot));
        Liste.Clear();
        foreach (var b in await transferts.ListerAsync()) Liste.Add(b);
    }

    partial void OnDepotSourceChanged(DepotResume? value)
    {
        // Les pièces viennent du dépôt de départ : changer de dépôt vide la liste.
        Lignes.Clear();
        Trouves.Clear();
        OnPropertyChanged(nameof(TexteLignes));
    }

    [RelayCommand]
    private Task Chercher() => ExecuterAsync(async () =>
    {
        Trouves.Clear();
        if (DepotSource is null) return;
        foreach (var a in await transferts.ArticlesDuDepotAsync(DepotSource.Id, Recherche)) Trouves.Add(a);
        Trouve = Trouves.FirstOrDefault();
        if (Trouves.Count == 0) Erreur($"Rien de rangé dans {DepotSource.Nom} pour « {Recherche} ».");
        else Message = null;
    });

    [RelayCommand]
    private void Ajouter()
    {
        if (Trouve is null) return;
        if (Lignes.Any(l => l.ArticleId == Trouve.ArticleId))
        {
            Erreur($"{Trouve.Code} est déjà dans la liste : changez sa quantité.");
            return;
        }
        var ligne = new LigneTransfertEdition(Trouve);
        ligne.PropertyChanged += (_, _) => OnPropertyChanged(nameof(TexteLignes));
        Lignes.Add(ligne);
        OnPropertyChanged(nameof(TexteLignes));
    }

    [RelayCommand]
    private void RetirerLigne(LigneTransfertEdition? ligne)
    {
        if (ligne is null) return;
        Lignes.Remove(ligne);
        OnPropertyChanged(nameof(TexteLignes));
    }

    [RelayCommand]
    private Task Valider() => ExecuterAsync(async () =>
    {
        if (DepotSource is null || DepotDestination is null || Lignes.Count == 0) return;
        if (!Dialogues.Confirmer($"Transférer {Lignes.Sum(l => l.Quantite):0.###} pièce(s) de {DepotSource.Nom} vers {DepotDestination.Nom} ?")) return;
        var r = await transferts.ValiderAsync(new TransfertSaisie
        {
            DepotSourceId = DepotSource.Id, DepotDestinationId = DepotDestination.Id, Transporteur = Transporteur, Note = Note,
            Lignes = Lignes.Select(l => new LigneTransfertSaisie(l.ArticleId, l.Quantite, Destination: l.Destination)).ToList(),
        });
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        Lignes.Clear();
        Trouves.Clear();
        Transporteur = null;
        Note = null;
        await ChargerAsync();
        Selection = Liste.FirstOrDefault(b => b.Id == r.Valeur);
        Succes($"Transfert {Selection?.Numero} validé : le bon s'ouvre pour impression (deux signatures).");
        WeakReferenceMessenger.Default.Send(new ImprimerTransfertMessage(r.Valeur));
    });

    [RelayCommand]
    private void Reimprimer()
    {
        if (Selection is { } b) WeakReferenceMessenger.Default.Send(new ImprimerTransfertMessage(b.Id));
    }

    [RelayCommand]
    private Task CreerDepot() => ExecuterAsync(async () =>
    {
        var r = await emplacements.CreerDepotAsync(CodeDepot ?? "", NomDepot ?? "", AdresseDepot);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        Succes($"Dépôt {NomDepot} créé, avec sa réception {CodesEmplacement.Normaliser(CodeDepot ?? "")}-REC. Ses emplacements se créent dans Emplacements / Plan.");
        CodeDepot = NomDepot = AdresseDepot = null;
        await ChargerAsync();
    });
}
