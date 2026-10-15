using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Impression;
using TruckParts.Services.Rapports;
using TruckParts.Services.Stock;

namespace TruckParts.App.ViewModels;

/// <summary>
/// Inventaire (docs/09 §7) : créer un comptage (tout, zone, allée, famille), imprimer la fiche, compter au scanner
/// (code → Entrée → quantité → Entrée), voir les écarts, valider (ajustements de stock) ou annuler.
/// </summary>
public sealed partial class InventairesViewModel(
    InventaireService inventaires,
    EmplacementService emplacements,
    ReferentielService referentiels,
    Infrastructure.ServiceImpression impression) : ModuleViewModel
{
    public IReadOnlyList<Choix<PerimetreInventaire>> Perimetres { get; } =
    [
        new(PerimetreInventaire.Allee, "Une allée (comptage tournant)"), new(PerimetreInventaire.Zone, "Une zone"),
        new(PerimetreInventaire.Famille, "Une famille"), new(PerimetreInventaire.Tout, "Tout le magasin"),
    ];

    public ObservableCollection<InventaireResume> Liste { get; } = [];
    public ObservableCollection<AlleeInventaire> Allees { get; } = [];
    public ObservableCollection<Choix<string>> Valeurs { get; } = [];
    public ObservableCollection<LigneInventaireDetail> Lignes { get; } = [];

    [ObservableProperty] private Choix<PerimetreInventaire>? _perimetre;
    [ObservableProperty] private Choix<string>? _valeur;
    [ObservableProperty] private string? _libelle;
    [ObservableProperty] private InventaireResume? _selection;
    [ObservableProperty] private InventaireDetail? _detail;
    [ObservableProperty] private string _code = "";
    [ObservableProperty] private decimal? _quantite;
    [ObservableProperty] private bool _ajouter;
    [ObservableProperty] private bool _nonComptesSeulement;
    [ObservableProperty] private bool _ecartsSeulement;
    [ObservableProperty] private bool _nonComptesAZero;
    [ObservableProperty] private LigneInventaireDetail? _ligneSelection;
    [ObservableProperty] private string? _derniereSaisie;

    public bool EnCours => Detail?.Resume.Statut == StatutInventaire.EnCours;
    public bool AvecValeur => Perimetre?.Valeur != PerimetreInventaire.Tout;

    /// <summary>Le scan est fait : la vue met le curseur dans la quantité (ou revient au code après l'enregistrement).</summary>
    public event EventHandler<bool>? Focus;

    public override async Task ChargerAsync()
    {
        Perimetre ??= Perimetres[0];
        await ChargerListeAsync(Selection?.Id);
        Allees.Clear();
        foreach (var a in await inventaires.AlleesAsync()) Allees.Add(a);
        await ChargerValeursAsync();
    }

    private async Task ChargerListeAsync(int? selection)
    {
        Liste.Clear();
        foreach (var i in await inventaires.ListerAsync()) Liste.Add(i);
        Selection = Liste.FirstOrDefault(i => i.Id == selection) ?? Liste.FirstOrDefault(i => i.Statut == StatutInventaire.EnCours);
    }

    partial void OnPerimetreChanged(Choix<PerimetreInventaire>? value)
    {
        OnPropertyChanged(nameof(AvecValeur));
        _ = ExecuterAsync(ChargerValeursAsync);
    }

    private async Task ChargerValeursAsync()
    {
        Valeurs.Clear();
        switch (Perimetre?.Valeur)
        {
            case PerimetreInventaire.Allee:
                foreach (var a in Allees)
                    Valeurs.Add(new(a.Allee, $"Allée {a.Allee} — {a.Articles} articles — " +
                        (a.DernierInventaireUtc is { } d ? $"compté le {DateUtcVersLocale.Formater(d)[..10]}" : "jamais compté")));
                break;
            case PerimetreInventaire.Zone:
                foreach (var z in await emplacements.ListerZonesAsync()) Valeurs.Add(new(z.Code, z.Libelle));
                break;
            case PerimetreInventaire.Famille:
                foreach (var f in (await referentiels.ListerFamillesAsync()).Where(f => f.ParentId is null)) Valeurs.Add(new(f.Id.ToString(), f.Nom));
                break;
        }
        Valeur = Valeurs.FirstOrDefault();
    }

    partial void OnSelectionChanged(InventaireResume? value) => _ = ExecuterAsync(RechargerDetailAsync);

    partial void OnNonComptesSeulementChanged(bool value) => FiltrerLignes();
    partial void OnEcartsSeulementChanged(bool value) => FiltrerLignes();

    partial void OnDetailChanged(InventaireDetail? value)
    {
        OnPropertyChanged(nameof(EnCours));
        FiltrerLignes();
    }

    private async Task RechargerDetailAsync() => Detail = Selection is null ? null : await inventaires.LireAsync(Selection.Id);

    private void FiltrerLignes()
    {
        Lignes.Clear();
        if (Detail is null) return;
        foreach (var l in Detail.Lignes.Where(l => (!NonComptesSeulement || !l.Comptee) && (!EcartsSeulement || l.Ecart is { } e && e != 0)))
            Lignes.Add(l);
    }

    [RelayCommand]
    private Task Creer() => ExecuterAsync(async () =>
    {
        if (Perimetre is null) return;
        var r = await inventaires.CreerAsync(Libelle, Perimetre.Valeur, AvecValeur ? Valeur?.Valeur : null);
        if (!Verifier(r, "Inventaire créé : imprimez la fiche de comptage ou comptez directement au scanner.")) return;
        Libelle = null;
        await ChargerListeAsync(r.Valeur);
        Focus?.Invoke(this, false);
    });

    /// <summary>Code scanné (Entrée) : on passe à la quantité.</summary>
    [RelayCommand]
    private void ValiderCode()
    {
        if (string.IsNullOrWhiteSpace(Code)) return;
        Focus?.Invoke(this, true);
    }

    [RelayCommand]
    private Task Compter() => ExecuterAsync(async () =>
    {
        if (Detail is null || string.IsNullOrWhiteSpace(Code)) return;
        if (Quantite is not { } q)
        {
            Erreur("Indiquez la quantité comptée.");
            return;
        }
        var r = await inventaires.CompterAsync(Detail.Resume.Id, Code, q, Ajouter);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            Focus?.Invoke(this, false);
            return;
        }
        var l = r.Valeur!;
        DerniereSaisie = $"{l.Code} — {l.Designation} : {l.QuantiteComptee:0.###} compté(s), {l.QuantiteTheorique:0.###} dans l'application" +
                         (l.Ecart is { } e && e != 0 ? $" → écart {e:+0.###;-0.###}" : " → juste") + (l.Ajoutee ? " (article ajouté à l'inventaire)" : "");
        Message = null;
        Code = "";
        Quantite = null;
        var id = Detail.Resume.Id;
        await ChargerListeAsync(id);
        Focus?.Invoke(this, false);
    });

    [RelayCommand]
    private Task EffacerComptage() => ExecuterAsync(async () =>
    {
        if (Detail is null || LigneSelection is not { Comptee: true } l) return;
        if (Verifier(await inventaires.EffacerComptageAsync(Detail.Resume.Id, l.Id), $"Comptage de {l.Code} effacé."))
            await ChargerListeAsync(Detail.Resume.Id);
    });

    [RelayCommand]
    private Task Valider() => ExecuterAsync(async () =>
    {
        if (Detail is null) return;
        var r = Detail.Resume;
        var nonComptes = r.Lignes - r.Comptees;
        var question = $"Valider l'inventaire {r.Numero} ? {r.Ecarts} écart(s) pour {r.ValeurEcarts:#,0.00} DA seront appliqués au stock."
            + (nonComptes > 0 ? NonComptesAZero ? $"\n\nATTENTION : {nonComptes} article(s) non compté(s) seront mis à ZÉRO." : $"\n\n{nonComptes} article(s) non compté(s) gardent leur stock." : "");
        if (!Dialogues.Confirmer(question)) return;
        if (Verifier(await inventaires.ValiderAsync(r.Id, NonComptesAZero), $"Inventaire {r.Numero} validé : le stock est corrigé."))
            await ChargerAsync();
    });

    [RelayCommand]
    private Task Annuler() => ExecuterAsync(async () =>
    {
        if (Detail is null || !Dialogues.Confirmer($"Annuler l'inventaire {Detail.Resume.Numero} ? Le stock ne change pas.")) return;
        if (Verifier(await inventaires.AnnulerAsync(Detail.Resume.Id), "Inventaire annulé."))
            await ChargerListeAsync(Detail.Resume.Id);
    });

    [RelayCommand]
    private Task ImprimerFiche(string? avecStock) => ExecuterAsync(async () =>
    {
        if (Detail is null) return;
        var fiche = await inventaires.FicheAsync(Detail.Resume.Id, avecStock == "oui");
        if (fiche is null) return;
        var contexte = await impression.ContexteAsync();
        var (modele, donnees) = ExportRapport.PourImpression(fiche, contexte.Societe);
        var choix = new ChoixApercu(fiche.Titre, new ModelePourImpression(0, fiche.Titre, modele));
        ApercuA4.Afficher(fiche.Titre, [choix], 0, (c, imprimante) => impression.Construire(c.Modele.Contenu, donnees, imprimante, null), contexte.Modele.ImprimanteA4,
            remarque: avecStock == "oui" ? "Avec le stock de l'application" : "Comptage à l'aveugle (sans le stock de l'application)");
    });
}
