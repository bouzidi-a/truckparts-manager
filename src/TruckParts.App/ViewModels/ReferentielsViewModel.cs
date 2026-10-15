using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>Familles et sous-familles, marques fabricants, marques et modèles de camions.</summary>
public sealed partial class ReferentielsViewModel(ReferentielService referentiels, SessionUtilisateur session) : ModuleViewModel
{
    private static readonly FamilleResume AucuneFamille = new(0, "(aucune : famille principale)", null, null, 0);

    public bool PeutModifier { get; } = session.Peut(Permissions.ArticlesGerer);

    public ObservableCollection<FamilleResume> Familles { get; } = [];
    public ObservableCollection<FamilleResume> FamillesMeres { get; } = [];
    public ObservableCollection<MarqueResume> Marques { get; } = [];
    public ObservableCollection<MarqueVehiculeResume> MarquesVehicules { get; } = [];
    public ObservableCollection<ModeleResume> Modeles { get; } = [];

    // Familles
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(FamilleEstNouvelle))] private FamilleResume? _familleSelection;
    [ObservableProperty] private string _nomFamille = "";
    [ObservableProperty] private FamilleResume? _familleMere;
    public bool FamilleEstNouvelle => FamilleSelection is null;

    // Marques fabricants
    [ObservableProperty] private MarqueResume? _marqueSelection;
    [ObservableProperty] private string _nomMarque = "";

    // Marques et modèles de camions
    [ObservableProperty] private MarqueVehiculeResume? _marqueVehiculeSelection;
    [ObservableProperty] private string _nomMarqueVehicule = "";
    [ObservableProperty] private ModeleResume? _modeleSelection;
    [ObservableProperty] private string _nomModele = "";
    [ObservableProperty] private string? _moteur;
    [ObservableProperty] private string? _puissance;

    public override async Task ChargerAsync()
    {
        await ChargerFamillesAsync(null);
        await ChargerMarquesAsync(null);
        await ChargerMarquesVehiculesAsync(null);
    }

    // ---------- Familles ----------

    partial void OnFamilleSelectionChanged(FamilleResume? value)
    {
        if (value is null) return;
        NomFamille = value.Nom;
        FamilleMere = FamillesMeres.FirstOrDefault(f => f.Id == (value.ParentId ?? 0));
    }

    [RelayCommand]
    private void NouvelleFamille()
    {
        FamilleSelection = null;
        NomFamille = "";
        FamilleMere = AucuneFamille;
    }

    [RelayCommand]
    private Task EnregistrerFamille() => ExecuterAsync(async () =>
    {
        if (FamilleSelection is { } existante)
        {
            if (Verifier(await referentiels.RenommerFamilleAsync(existante.Id, NomFamille), "Famille renommée."))
                await ChargerFamillesAsync(existante.Id);
            return;
        }
        var resultat = await referentiels.CreerFamilleAsync(NomFamille, FamilleMere is { Id: > 0 } mere ? mere.Id : null);
        if (Verifier(resultat, "Famille créée.")) await ChargerFamillesAsync(resultat.Valeur);
    });

    [RelayCommand]
    private Task SupprimerFamille() => ExecuterAsync(async () =>
    {
        if (FamilleSelection is not { } famille || !Dialogues.Confirmer($"Supprimer la famille « {famille.NomComplet} » ?")) return;
        if (Verifier(await referentiels.SupprimerFamilleAsync(famille.Id), "Famille supprimée.")) await ChargerFamillesAsync(null);
    });

    private async Task ChargerFamillesAsync(int? selection)
    {
        var liste = await referentiels.ListerFamillesAsync();
        Familles.Clear();
        foreach (var f in liste) Familles.Add(f);
        FamillesMeres.Clear();
        FamillesMeres.Add(AucuneFamille);
        foreach (var f in liste.Where(f => !f.EstSousFamille)) FamillesMeres.Add(f);
        if (Familles.FirstOrDefault(f => f.Id == selection) is { } choisie) FamilleSelection = choisie;
        else NouvelleFamille();
    }

    // ---------- Marques fabricants ----------

    partial void OnMarqueSelectionChanged(MarqueResume? value)
    {
        if (value is not null) NomMarque = value.Nom;
    }

    [RelayCommand]
    private void NouvelleMarque()
    {
        MarqueSelection = null;
        NomMarque = "";
    }

    [RelayCommand]
    private Task EnregistrerMarque() => ExecuterAsync(async () =>
    {
        if (MarqueSelection is { } existante)
        {
            if (Verifier(await referentiels.RenommerMarqueFabricantAsync(existante.Id, NomMarque), "Marque renommée."))
                await ChargerMarquesAsync(existante.Id);
            return;
        }
        var resultat = await referentiels.CreerMarqueFabricantAsync(NomMarque);
        if (Verifier(resultat, "Marque créée.")) await ChargerMarquesAsync(resultat.Valeur);
    });

    [RelayCommand]
    private Task SupprimerMarque() => ExecuterAsync(async () =>
    {
        if (MarqueSelection is not { } marque || !Dialogues.Confirmer($"Supprimer la marque « {marque.Nom} » ?")) return;
        if (Verifier(await referentiels.SupprimerMarqueFabricantAsync(marque.Id), "Marque supprimée.")) await ChargerMarquesAsync(null);
    });

    private async Task ChargerMarquesAsync(int? selection)
    {
        Marques.Clear();
        foreach (var m in await referentiels.ListerMarquesFabricantsAsync()) Marques.Add(m);
        if (Marques.FirstOrDefault(m => m.Id == selection) is { } choisie) MarqueSelection = choisie;
        else NouvelleMarque();
    }

    // ---------- Camions ----------

    partial void OnMarqueVehiculeSelectionChanged(MarqueVehiculeResume? value)
    {
        NomMarqueVehicule = value?.Nom ?? "";
        _ = ExecuterAsync(() => ChargerModelesAsync(null));
    }

    partial void OnModeleSelectionChanged(ModeleResume? value)
    {
        if (value is null) return;
        NomModele = value.Nom;
        Moteur = value.Moteur;
        Puissance = value.Puissance;
    }

    [RelayCommand]
    private void NouvelleMarqueVehicule() => MarqueVehiculeSelection = null;

    [RelayCommand]
    private Task EnregistrerMarqueVehicule() => ExecuterAsync(async () =>
    {
        if (MarqueVehiculeSelection is { } existante)
        {
            if (Verifier(await referentiels.RenommerMarqueVehiculeAsync(existante.Id, NomMarqueVehicule), "Marque renommée."))
                await ChargerMarquesVehiculesAsync(existante.Id);
            return;
        }
        var resultat = await referentiels.CreerMarqueVehiculeAsync(NomMarqueVehicule);
        if (Verifier(resultat, "Marque de camion créée.")) await ChargerMarquesVehiculesAsync(resultat.Valeur);
    });

    [RelayCommand]
    private Task SupprimerMarqueVehicule() => ExecuterAsync(async () =>
    {
        if (MarqueVehiculeSelection is not { } marque || !Dialogues.Confirmer($"Supprimer la marque « {marque.Nom} » ?")) return;
        if (Verifier(await referentiels.SupprimerMarqueVehiculeAsync(marque.Id), "Marque supprimée.")) await ChargerMarquesVehiculesAsync(null);
    });

    [RelayCommand]
    private void NouveauModele()
    {
        ModeleSelection = null;
        NomModele = "";
        Moteur = Puissance = null;
    }

    [RelayCommand]
    private Task EnregistrerModele() => ExecuterAsync(async () =>
    {
        if (MarqueVehiculeSelection is not { } marque)
        {
            Erreur("Choisissez d'abord la marque du camion dans la liste de gauche.");
            return;
        }
        var resultat = await referentiels.EnregistrerModeleAsync(ModeleSelection?.Id, marque.Id, NomModele, Moteur, Puissance);
        if (Verifier(resultat, "Modèle enregistré.")) await ChargerModelesAsync(resultat.Valeur);
    });

    [RelayCommand]
    private Task SupprimerModele() => ExecuterAsync(async () =>
    {
        if (ModeleSelection is not { } modele || !Dialogues.Confirmer($"Supprimer le modèle « {modele.NomComplet} » ?")) return;
        if (Verifier(await referentiels.SupprimerModeleAsync(modele.Id), "Modèle supprimé.")) await ChargerModelesAsync(null);
    });

    private async Task ChargerMarquesVehiculesAsync(int? selection)
    {
        MarquesVehicules.Clear();
        foreach (var m in await referentiels.ListerMarquesVehiculesAsync()) MarquesVehicules.Add(m);
        MarqueVehiculeSelection = MarquesVehicules.FirstOrDefault(m => m.Id == selection) ?? MarquesVehicules.FirstOrDefault();
    }

    private async Task ChargerModelesAsync(int? selection)
    {
        Modeles.Clear();
        if (MarqueVehiculeSelection is { } marque)
            foreach (var m in await referentiels.ListerModelesAsync(marque.Id)) Modeles.Add(m);
        if (Modeles.FirstOrDefault(m => m.Id == selection) is { } choisi) ModeleSelection = choisi;
        else NouveauModele();
    }
}
