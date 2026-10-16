using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Services;
using TruckParts.Services.Impression;
using TruckParts.Services.Rapports;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

public sealed partial class EtapeLigne(EtapeSuivie e) : ObservableObject
{
    public EtapeMiseEnService Etape { get; } = e.Etape;
    public string Groupe => Etape.Groupe;
    public string Titre => Etape.Titre;
    public string Detail => Etape.Detail;
    public bool AEcran => Etape.Module is not null;

    [ObservableProperty] private bool _fait = e.Etat.Fait;
    [ObservableProperty] private string? _note = e.Etat.Note;
    [ObservableProperty] private string _qui = e.Etat.Fait ? $"{e.Etat.Par} · {e.Etat.LeUtc:dd/MM/yyyy}" : "";
}

/// <summary>
/// Mise en service du magasin (étape 7, docs/14) : la liste des étapes cochées par le gérant, le contrôle des données
/// reprises (doublons à fusionner, prix, coûts, stock) et les chiffres d'ouverture à comparer avec l'ancien système.
/// </summary>
public sealed partial class MiseEnServiceViewModel(
    MiseEnServiceService miseEnService, NettoyageService nettoyage, ServiceImpression impression, SessionUtilisateur session, IServiceProvider services) : ModuleViewModel
{
    public bool PeutCocher { get; } = session.Peut(Permissions.ParametresModifier);

    public ObservableCollection<EtapeLigne> Etapes { get; } = [];
    public ObservableCollection<PointNettoyage> Points { get; } = [];
    private List<PointNettoyage> _tousPoints = [];

    public IReadOnlyList<string> Filtres { get; } = ["Tout", "À corriger", "À vérifier", "Conseils", "Doublons"];

    [ObservableProperty] private EtapeLigne? _etapeChoisie;
    [ObservableProperty] private string _avancement = "";
    [ObservableProperty] private double _pourcentage;
    [ObservableProperty] private string _filtre = "Tout";
    [ObservableProperty] private PointNettoyage? _pointChoisi;
    [ObservableProperty] private string _resumePoints = "";
    [ObservableProperty] private BilanOuverture? _bilan;

    public bool PeutFusionner => PointChoisi?.Groupe is not null;
    partial void OnPointChoisiChanged(PointNettoyage? value) => OnPropertyChanged(nameof(PeutFusionner));
    partial void OnFiltreChanged(string value) => Filtrer();

    public override async Task ChargerAsync()
    {
        await ChargerEtapesAsync();
        await ControlerAsync();
    }

    private async Task ChargerEtapesAsync()
    {
        var code = EtapeChoisie?.Etape.Code;
        Etapes.Clear();
        foreach (var e in await miseEnService.LireAsync()) Etapes.Add(new EtapeLigne(e));
        EtapeChoisie = Etapes.FirstOrDefault(e => e.Etape.Code == code);
        var faites = Etapes.Count(e => e.Fait);
        Avancement = $"{faites} étape(s) faite(s) sur {Etapes.Count}";
        Pourcentage = Etapes.Count == 0 ? 0 : 100.0 * faites / Etapes.Count;
    }

    private async Task ControlerAsync()
    {
        _tousPoints = (await nettoyage.ControlerAsync()).ToList();
        Bilan = await nettoyage.BilanAsync();
        var bloquants = _tousPoints.Count(p => p.Gravite == GraviteNettoyage.Bloquant);
        var avertissements = _tousPoints.Count(p => p.Gravite == GraviteNettoyage.Avertissement);
        ResumePoints = _tousPoints.Count == 0
            ? "Aucun point : les données reprises sont propres."
            : $"{bloquants} à corriger · {avertissements} à vérifier · {_tousPoints.Count - bloquants - avertissements} conseil(s)";
        Filtrer();
    }

    private void Filtrer()
    {
        Points.Clear();
        foreach (var p in _tousPoints.Where(p => Filtre switch
                 {
                     "À corriger" => p.Gravite == GraviteNettoyage.Bloquant,
                     "À vérifier" => p.Gravite == GraviteNettoyage.Avertissement,
                     "Conseils" => p.Gravite == GraviteNettoyage.Conseil,
                     "Doublons" => p.Groupe is not null,
                     _ => true,
                 }))
            Points.Add(p);
    }

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(ChargerAsync);

    [RelayCommand]
    private Task Basculer(EtapeLigne? ligne) => ExecuterAsync(async () =>
    {
        if (ligne is null) return;
        // La case est déjà cochée / décochée à l'écran : on enregistre ce nouvel état.
        if (Verifier(await miseEnService.CocherAsync(ligne.Etape.Code, ligne.Fait, ligne.Note), ligne.Fait ? $"« {ligne.Titre} » : fait." : $"« {ligne.Titre} » : à refaire."))
            await ChargerEtapesAsync();
        else
            ligne.Fait = !ligne.Fait;
    });

    [RelayCommand]
    private Task EnregistrerNote() => ExecuterAsync(async () =>
    {
        if (EtapeChoisie is not { } e) return;
        Verifier(await miseEnService.CocherAsync(e.Etape.Code, e.Fait, e.Note), "Note enregistrée.");
    });

    [RelayCommand]
    private void OuvrirEcran()
    {
        if (EtapeChoisie?.Etape.Module is { } module && module != "mise-en-service")
            WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage(module));
    }

    [RelayCommand]
    private Task Imprimer() => ExecuterAsync(async () =>
    {
        var tableau = await miseEnService.TableauAsync();
        var contexte = await impression.ContexteAsync();
        var (modele, donnees) = ExportRapport.PourImpression(tableau, contexte.Societe);
        var choix = new ChoixApercu(tableau.Titre, new ModelePourImpression(0, tableau.Titre, modele));
        ApercuA4.Afficher(tableau.Titre, [choix], 0, (c, imprimante) => impression.Construire(c.Modele.Contenu, donnees, imprimante, null), contexte.Modele.ImprimanteA4);
    });

    [RelayCommand]
    private void OuvrirFiche()
    {
        if (PointChoisi is not { } p) return;
        switch (p.Fiche)
        {
            case FicheNettoyage.Article: ArticlesViewModel.OuvrirFiche(services, p.Id, null); break;
            case FicheNettoyage.Client: ClientsViewModel.OuvrirFiche(services, p.Id, null); break;
            default: FournisseursViewModel.OuvrirFiche(services, p.Id, null); break;
        }
    }

    /// <summary>Garde la fiche choisie et y fusionne les autres fiches du même doublon (celles sans histoire).</summary>
    [RelayCommand]
    private Task Fusionner() => ExecuterAsync(async () =>
    {
        if (PointChoisi is not { Groupe: { } groupe } garde) return;
        var autres = _tousPoints.Where(p => p.Groupe == groupe && p.Fiche == garde.Fiche && p.Id != garde.Id).DistinctBy(p => p.Id).ToList();
        if (autres.Count == 0) return;
        if (!Dialogues.Confirmer($"Garder {garde.Code} {garde.Libelle} et y fusionner :\n" +
                                 string.Join("\n", autres.Select(a => $"  • {a.Code} {a.Libelle}")) +
                                 "\n\nLeurs références, stock, emplacements (ou camions, solde d'ouverture) passent sur la fiche gardée ; elles sont ensuite désactivées."))
            return;
        var erreurs = new List<string>();
        foreach (var a in autres)
        {
            var r = garde.Fiche switch
            {
                FicheNettoyage.Article => await nettoyage.FusionnerArticlesAsync(garde.Id, a.Id),
                FicheNettoyage.Client => await nettoyage.FusionnerClientsAsync(garde.Id, a.Id),
                _ => await nettoyage.FusionnerFournisseursAsync(garde.Id, a.Id),
            };
            if (!r.Ok) erreurs.Add(r.Erreur!);
        }
        await ControlerAsync();
        if (erreurs.Count == 0) Succes($"{autres.Count} fiche(s) fusionnée(s) dans {garde.Code}.");
        else Erreur(string.Join("\n", erreurs));
    });
}
