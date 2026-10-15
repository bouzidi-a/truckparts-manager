using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.Domain;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

public sealed record EtapeProjet(string Numero, string Titre, string Statut)
{
    public bool Terminee => Statut == "Terminée";
    public bool EnCours => Statut == "Prochaine";
}

public sealed partial class TableauDeBordViewModel(
    SessionUtilisateur session,
    ParametresService parametres,
    SauvegardeService sauvegardes) : ModuleViewModel
{
    public override bool PeutFermer => false;

    public string Bonjour => $"Bonjour, {session.NomComplet}";
    public bool PeutRenseignerSociete => session.Peut(Permissions.ParametresModifier);

    [ObservableProperty] private string _nomSociete = "";
    [ObservableProperty] private bool _societeIncomplete;
    [ObservableProperty] private string _champsManquants = "";
    [ObservableProperty] private string _derniereSauvegarde = "—";
    [ObservableProperty] private int _nombreSauvegardes;

    public IReadOnlyList<EtapeProjet> Etapes { get; } =
    [
        new("0", "Décisions et installation", "Terminée"),
        new("1", "Fondations : connexion, utilisateurs, paramètres, sauvegarde", "Terminée"),
        new("2", "Articles et stock, rayons, recherche par références", "Terminée"),
        new("3", "Clients et fournisseurs", "Terminée"),
        new("4", "Vente en comptoir et documents de vente", "Terminée"),
        new("4b", "Éditeur de factures complet", "Prochaine"),
        new("5", "Achats", "À venir"),
        new("6", "Rapports, inventaire, tableau de bord", "À venir"),
        new("7", "Mise en service", "À venir"),
    ];

    public override async Task ChargerAsync()
    {
        var societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        NomSociete = string.IsNullOrWhiteSpace(societe.RaisonSociale) ? "Magasin non renseigné" : societe.RaisonSociale;
        var manquants = SocieteViewModel.ChampsFactureManquants(societe);
        SocieteIncomplete = manquants.Count > 0;
        ChampsManquants = string.Join(", ", manquants);

        var fichiers = sauvegardes.Lister(await sauvegardes.LireConfigAsync());
        NombreSauvegardes = fichiers.Count;
        DerniereSauvegarde = fichiers.FirstOrDefault()?.Date.ToString("dd/MM/yyyy à HH:mm") ?? "aucune pour l'instant";
    }

    [RelayCommand]
    private void OuvrirSociete() => WeakReferenceMessenger.Default.Send(new OuvrirModuleMessage("societe"));
}
