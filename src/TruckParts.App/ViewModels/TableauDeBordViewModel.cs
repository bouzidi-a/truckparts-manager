using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.Domain;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Rapports;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

public sealed record EtapeProjet(string Numero, string Titre, string Statut)
{
    public bool Terminee => Statut == "Terminée";
    public bool EnCours => Statut == "Prochaine";
}

/// <summary>Une barre du graphique des 14 derniers jours.</summary>
public sealed record BarreJour(string Jour, string Montant, double Hauteur);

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

    public IReadOnlyList<EtapeProjet> Etapes { get; } =
    [
        new("0", "Décisions et installation", "Terminée"),
        new("1", "Fondations : connexion, utilisateurs, paramètres, sauvegarde", "Terminée"),
        new("2", "Articles et stock, rayons, recherche par références", "Terminée"),
        new("3", "Clients et fournisseurs", "Terminée"),
        new("4", "Vente en comptoir et documents de vente", "Terminée"),
        new("4b", "Éditeur de factures complet", "Terminée"),
        new("5", "Achats", "Terminée"),
        new("6", "Rapports, inventaire, tableau de bord", "Terminée"),
        new("7", "Documents « plus tard », plusieurs postes, mise en service", "Terminée"),
        new("+", "Options : catalogues fournisseurs, copie hors du magasin", "Terminée"),
    ];

    public override async Task ChargerAsync()
    {
        var societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        NomSociete = string.IsNullOrWhiteSpace(societe.RaisonSociale) ? Infrastructure.Traduction.T("Magasin non renseigné") : societe.RaisonSociale;
        var manquants = SocieteViewModel.ChampsFactureManquants(societe);
        SocieteIncomplete = manquants.Count > 0;
        ChampsManquants = string.Join(", ", manquants);

        var fichiers = sauvegardes.Lister(await sauvegardes.LireConfigAsync());
        NombreSauvegardes = fichiers.Count;
        DerniereSauvegarde = fichiers.FirstOrDefault()?.Date.ToString("dd/MM/yyyy à HH:mm") ?? "aucune pour l'instant";
        AlerteCopie = copieExterne.Alerte();

        Chiffres = await rapports.TableauDeBordAsync();
        var max = Math.Max(Chiffres.DerniersJours.Max(j => j.Ca), 1);
        Barres = Chiffres.DerniersJours.Select(j => new BarreJour(j.Jour.ToString("dd/MM"), $"{j.Ca:#,0} DA", Math.Max((double)(j.Ca / max) * 90, j.Ca > 0 ? 3 : 1))).ToList();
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
