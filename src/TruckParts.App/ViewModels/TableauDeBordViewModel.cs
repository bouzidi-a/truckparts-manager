using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.Domain;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Rapports;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>Une barre du graphique des 14 derniers jours ; celle du jour est mise en avant.</summary>
public sealed record BarreJour(string Jour, string Montant, double Hauteur, bool Aujourdhui = false);

public sealed partial class TableauDeBordViewModel(
    SessionUtilisateur session,
    ParametresService parametres,
    SauvegardeService sauvegardes,
    RapportService rapports,
    CopieExterneService copieExterne) : ModuleViewModel
{
    public override bool PeutFermer => false;

    public string Bonjour => $"{Infrastructure.Traduction.T("Bonjour")}, {session.NomComplet}";
    public bool PeutRenseignerSociete => session.Peut(Permissions.ParametresModifier);

    [ObservableProperty] private string _nomSociete = "";
    [ObservableProperty] private bool _societeIncomplete;
    [ObservableProperty] private string _champsManquants = "";
    [ObservableProperty] private string _derniereSauvegarde = "—";
    [ObservableProperty] private int _nombreSauvegardes;
    [ObservableProperty] private string? _alerteCopie;
    public bool PeutGererSauvegardes => session.Peut(Permissions.SauvegardeGerer);
    [ObservableProperty] private TableauDeBord? _chiffres;
    [ObservableProperty] private IReadOnlyList<BarreJour> _barres = [];

    public bool PeutVoirRapports => session.Peut(Permissions.RapportsConsulter);
    public bool PeutVoirMarge => session.Peut(Permissions.PrixAchatVoir);

    public bool PeutVendre => session.Peut(Permissions.VentesVendre);
    public bool PeutAcheter => session.Peut(Permissions.AchatsGerer);

    /// <summary>« mardi 21 octobre 2026 » (en arabe : « الثلاثاء 21 أكتوبر 2026 »).</summary>
    public string DateDuJour => DateTime.Now.ToString("dddd d MMMM yyyy",
        System.Globalization.CultureInfo.GetCultureInfo(Infrastructure.Traduction.EstArabe ? "ar-DZ" : "fr-FR"));

    [ObservableProperty] private string _totalPeriode = "";
    [ObservableProperty] private bool _aucuneVente;

    public override async Task ChargerAsync()
    {
        var societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        NomSociete = string.IsNullOrWhiteSpace(societe.RaisonSociale) ? Infrastructure.Traduction.T("Magasin non renseigné") : societe.RaisonSociale;
        var manquants = SocieteViewModel.ChampsFactureManquants(societe);
        SocieteIncomplete = manquants.Count > 0;
        ChampsManquants = string.Join(", ", manquants);

        var fichiers = sauvegardes.Lister(await sauvegardes.LireConfigAsync());
        NombreSauvegardes = fichiers.Count;
        DerniereSauvegarde = fichiers.FirstOrDefault()?.Date.ToString("dd/MM/yyyy à HH:mm") ?? Infrastructure.Traduction.T("aucune pour l'instant");
        AlerteCopie = copieExterne.Alerte();

        Chiffres = await rapports.TableauDeBordAsync();
        var max = Math.Max(Chiffres.DerniersJours.Max(j => j.Ca), 1);
        Barres = Chiffres.DerniersJours.Select(j => new BarreJour(j.Jour.ToString("dd/MM"), $"{Infrastructure.NombreFrancais.Ecrire(j.Ca)} DA",
            Math.Max((double)(j.Ca / max) * 120, j.Ca > 0 ? 4 : 2), j.Jour.Date == DateTime.Today)).ToList();
        TotalPeriode = Infrastructure.NombreFrancais.Ecrire(Chiffres.DerniersJours.Sum(j => j.Ca), true);
        AucuneVente = Chiffres.DerniersJours.All(j => j.Ca == 0);
    }

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(ChargerAsync);

    [RelayCommand]
    private void OuvrirModule(string? code)
    {
        if (code is not null) WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage(code));
    }

    [RelayCommand]
    private void OuvrirSociete() => WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("societe"));

    [RelayCommand]
    private void OuvrirSauvegarde() => WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("sauvegarde"));
}
