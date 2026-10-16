using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Services;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>
/// Où ce PC trouve la base : seul (fichier local) ou sur le serveur du magasin (docs/13). Fenêtre ouverte depuis la
/// connexion (serveur injoignable, nouveau poste) ou depuis le module « Poste et base de données ». La copie des données
/// de ce PC vers le serveur n'est proposée que depuis l'application, à un utilisateur qui en a le droit.
/// </summary>
public sealed partial class BaseDonneesViewModel : FenetreDialogueViewModel
{
    private readonly AppPaths _chemins;
    private readonly ConfigurationBase _actuelle;
    private readonly ReseauService? _reseau;

    public BaseDonneesViewModel(AppPaths chemins, ConfigurationBase actuelle, ReseauService? reseau, string? probleme = null)
    {
        _chemins = chemins;
        _actuelle = actuelle;
        _reseau = reseau;
        Probleme = probleme;
        _surServeur = actuelle.Mode == ModeBase.Serveur;
        _hote = actuelle.Hote;
        _port = actuelle.Port;
        _base = actuelle.Base;
        _utilisateur = actuelle.Utilisateur;
        _estServeur = actuelle.EstServeur;
        MotDePasse = actuelle.LireMotDePasse() ?? "";
        NomPoste = Environment.MachineName;
    }

    public string? Probleme { get; }
    public string NomPoste { get; }
    public string CheminLocal => _chemins.CheminBase;

    /// <summary>La base locale de ce PC peut être copiée sur le serveur (passage en réseau, depuis l'application).</summary>
    public bool CopiePossible => _reseau is not null && _actuelle.Mode == ModeBase.Local;

    public string MotDePasse { get; set; }

    [ObservableProperty] private bool _surServeur;
    [ObservableProperty] private string _hote;
    [ObservableProperty] private int _port;
    [ObservableProperty] private string _base;
    [ObservableProperty] private string _utilisateur;
    [ObservableProperty] private bool _estServeur;
    [ObservableProperty] private bool _copierDonnees;
    [ObservableProperty] private string? _resultatTest;
    [ObservableProperty] private string? _avancement;

    public bool AfficherCopie => CopiePossible && SurServeur;
    partial void OnSurServeurChanged(bool value) => OnPropertyChanged(nameof(AfficherCopie));

    /// <summary>Vrai quand la fenêtre se ferme sur un réglage enregistré : l'application doit redémarrer.</summary>
    public bool Enregistre { get; private set; }

    private ConfigurationBase Nouvelle()
    {
        var c = new ConfigurationBase
        {
            Mode = SurServeur ? ModeBase.Serveur : ModeBase.Local,
            Hote = (Hote ?? "").Trim(), Port = Port, Base = (Base ?? "").Trim(), Utilisateur = (Utilisateur ?? "").Trim(), EstServeur = SurServeur && EstServeur,
        };
        c.DefinirMotDePasse(MotDePasse);
        return c;
    }

    private string? Verifier(ConfigurationBase c)
    {
        if (c.Mode == ModeBase.Local) return null;
        if (c.Hote.Length == 0) return "Indiquez l'adresse du serveur : le nom du PC serveur (ex. CAISSE-1) ou son adresse IP (ex. 192.168.1.10).";
        if (c.Port is < 1 or > 65535) return "Le port est un nombre entre 1 et 65535 (5432 d'habitude).";
        if (c.Base.Length == 0 || c.Utilisateur.Length == 0) return "Indiquez la base et l'utilisateur (truckparts par défaut).";
        if (string.IsNullOrEmpty(MotDePasse)) return "Indiquez le mot de passe de la base (celui choisi avec PreparerServeur.ps1).";
        return null;
    }

    [RelayCommand]
    private Task Tester() => ExecuterAsync(async () =>
    {
        ResultatTest = null;
        var c = Nouvelle();
        if (Verifier(c) is { } erreur)
        {
            Erreur = erreur;
            return;
        }
        if (c.Mode == ModeBase.Local)
        {
            ResultatTest = "Base locale : rien à tester.";
            return;
        }
        if (await ConnexionBase.TesterAsync(c) is { } probleme)
        {
            Erreur = probleme;
            return;
        }
        var etat = await ReseauService.PreparerServeurAsync(c);
        ResultatTest = etat.Vide
            ? "Connexion réussie. La base du serveur est vide."
            : $"Connexion réussie. Sur le serveur : {etat.Articles} articles, {etat.Clients} clients, {etat.Documents} documents, {etat.Utilisateurs} utilisateurs.";
        if (CopiePossible) CopierDonnees = etat.Vide;
    });

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        var c = Nouvelle();
        if (Verifier(c) is { } erreur)
        {
            Erreur = erreur;
            return;
        }
        if (c.Mode == ModeBase.Serveur)
        {
            if (await ConnexionBase.TesterAsync(c) is { } probleme)
            {
                Erreur = probleme;
                return;
            }
            var etat = await ReseauService.PreparerServeurAsync(c);
            if (CopierDonnees && AfficherCopie)
            {
                if (!etat.Vide && !Dialogues.Confirmer(
                        $"Le serveur contient déjà {etat.Articles} articles, {etat.Clients} clients et {etat.Documents} documents.\n\n" +
                        "Les remplacer par les données de ce PC ? (Une sauvegarde de ce PC est faite avant.)"))
                    return;
                var progres = new Progress<string>(m => Avancement = m);
                var r = await _reseau!.CopierVersServeurAsync(c, progres);
                if (!r.Ok)
                {
                    Erreur = r.Erreur;
                    return;
                }
                Avancement = $"Données copiées sur le serveur ({r.Valeur!.Lignes} lignes).";
            }
            else if (etat.Vide && _actuelle.Mode == ModeBase.Local && !Dialogues.Confirmer(
                         "La base du serveur est vide et les données de ce PC ne seront pas copiées.\n\n" +
                         "Continuer quand même ? (Pour copier les données de ce PC, ouvrez ce réglage depuis l'application : Paramètres › Poste et base de données.)"))
                return;
        }
        else if (_actuelle.Mode == ModeBase.Serveur && !Dialogues.Confirmer(
                     "Ce PC va travailler seul, sur sa base locale : il ne verra plus les ventes et le stock des autres postes.\n\nContinuer ?"))
            return;

        ConnexionBase.Enregistrer(_chemins, c);
        Enregistre = true;
        Terminer();
    });

    [RelayCommand]
    private void Quitter() => Terminer();
}

/// <summary>Module Paramètres › Poste et base de données : où est la base, postes connectés, réglage de la connexion.</summary>
public sealed partial class PosteViewModel(ReseauService reseau, AppPaths chemins, ConfigurationBase config, SessionUtilisateur session) : ModuleViewModel
{
    public string NomPoste { get; } = Environment.MachineName;
    public string Description => reseau.DescriptionBase;
    public bool SurServeur => config.Mode == ModeBase.Serveur;
    public string Version { get; } = typeof(PosteViewModel).Assembly.GetName().Version?.ToString(3) ?? "";
    public ObservableCollection<PosteConnecte> Postes { get; } = [];

    public override async Task ChargerAsync()
    {
        Postes.Clear();
        foreach (var p in await reseau.PostesConnectesAsync()) Postes.Add(p);
    }

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(ChargerAsync);

    [RelayCommand]
    private void ReglerConnexion()
    {
        var copie = session.Peut(Permissions.ParametresModifier) && session.Peut(Permissions.SauvegardeGerer) ? reseau : null;
        var vm = new BaseDonneesViewModel(chemins, config, copie);
        new Views.BaseDonneesWindow(vm) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
        if (vm.Enregistre && Dialogues.Confirmer("Réglage enregistré. Redémarrer l'application maintenant pour l'appliquer ?"))
            App.Redemarrer();
    }
}
