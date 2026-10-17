using System.Collections.ObjectModel;
using System.Reflection;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TruckParts.App.Infrastructure;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>Demande d'ouverture d'un module depuis n'importe quel écran (ex. le tableau de bord).</summary>
public sealed record OuvrirModuleMessage(string Code);

/// <summary>Demande d'ouverture d'un onglet déjà préparé (ex. la fiche d'un article). Réactivé s'il est déjà ouvert.</summary>
public sealed record OuvrirOngletMessage(ModuleViewModel Onglet);

/// <summary>La fenêtre principale : menu, onglets ouverts, barre du haut et barre d'état.</summary>
public sealed partial class ShellViewModel : ObservableObject, IRecipient<OuvrirModuleMessage>, IRecipient<OuvrirOngletMessage>
{
    private readonly IServiceProvider _services;
    private readonly SessionUtilisateur _session;
    private readonly SauvegardeService _sauvegardes;
    private readonly ThemeService _theme;
    private readonly ParametresService _parametres;
    private readonly DispatcherTimer _minuterieSauvegarde = new() { Interval = TimeSpan.FromMinutes(30) };

    public ShellViewModel(IServiceProvider services, SessionUtilisateur session, SauvegardeService sauvegardes,
        ThemeService theme, ParametresService parametres)
    {
        _services = services;
        _session = session;
        _sauvegardes = sauvegardes;
        _theme = theme;
        _parametres = parametres;

        Sections = new ObservableCollection<SectionNavigation>(
            CatalogueModules.Sections
                .Select(s => new SectionNavigation(Traduction.T(s.Section),
                    s.Modules.Where(EstAutorise).Select(m => m with { Titre = Traduction.T(m.Titre), Description = Traduction.T(m.Description) }).ToList(), s.Ouverte))
                .Where(s => s.Modules.Count > 0));

        _minuterieSauvegarde.Tick += async (_, _) => await SauvegardeQuotidienneAsync();
        WeakReferenceMessenger.Default.Register<OuvrirModuleMessage>(this);
        WeakReferenceMessenger.Default.Register<OuvrirOngletMessage>(this);
    }

    public ObservableCollection<SectionNavigation> Sections { get; }
    public ObservableCollection<ModuleViewModel> Onglets { get; } = [];

    [ObservableProperty] private ModuleViewModel? _ongletActif;
    [ObservableProperty] private string _derniereSauvegarde = "—";
    [ObservableProperty] private string _messageStatut = "";
    [ObservableProperty] private string _texteRecherche = "";
    [ObservableProperty] private string _nomSociete = "";

    public string Utilisateur => _session.NomComplet;
    public string Role => Traduction.T(_session.RoleNom);
    public string Initiales => string.Concat(_session.NomComplet.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(m => char.ToUpperInvariant(m[0])));
    public string Poste => AuditService.Poste;
    public string Version => $"Version {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
    public bool ThemeSombre => _theme.EstSombre;

    /// <summary>Le bouton de langue montre l'autre langue : « ع » pour passer à l'arabe, « FR » pour revenir au français.</summary>
    public string LibelleLangue => Traduction.EstArabe ? "FR" : "ع";
    public event EventHandler? LangueChangee;

    public event EventHandler? DeconnexionDemandee;
    public event EventHandler? ChangementMotDePasseDemande;

    public async Task ChargerAsync()
    {
        OuvrirParCode(CatalogueModules.CodeTableauDeBord);
        var societe = await _parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        NomSociete = societe.RaisonSociale;
        await MettreAJourDerniereSauvegardeAsync();
        _minuterieSauvegarde.Start();
    }

    public void Arreter()
    {
        _minuterieSauvegarde.Stop();
        WeakReferenceMessenger.Default.UnregisterAll(this);
    }

    public void Receive(OuvrirModuleMessage message) => OuvrirParCode(message.Code);

    public void Receive(OuvrirOngletMessage message)
    {
        var existant = Onglets.FirstOrDefault(o => o.Code == message.Onglet.Code);
        if (existant is not null)
        {
            OngletActif = existant;
            return;
        }
        Onglets.Add(message.Onglet);
        OngletActif = message.Onglet;
        _ = message.Onglet.ChargerEnSecuriteAsync();
    }

    [RelayCommand]
    private void Ouvrir(ModuleDefinition? definition)
    {
        if (definition is null || !EstAutorise(definition)) return;

        var existant = Onglets.FirstOrDefault(o => o.Code == definition.Code);
        if (existant is not null)
        {
            OngletActif = existant;
            return;
        }

        ModuleViewModel onglet = definition.TypeViewModel is { } type
            ? (ModuleViewModel)_services.GetRequiredService(type)
            : new ModuleAVenirViewModel(definition);
        onglet.Initialiser(definition);
        Onglets.Add(onglet);
        OngletActif = onglet;
        _ = onglet.ChargerEnSecuriteAsync();
    }

    [RelayCommand]
    private void OuvrirParCode(string? code) =>
        Ouvrir(CatalogueModules.Tous.FirstOrDefault(m => m.Code == code));

    [RelayCommand]
    private void FermerOnglet(ModuleViewModel? onglet)
    {
        if (onglet is null || !onglet.PeutFermer) return;
        var index = Onglets.IndexOf(onglet);
        Onglets.Remove(onglet);
        if (OngletActif is null || OngletActif == onglet)
            OngletActif = Onglets.Count == 0 ? null : Onglets[Math.Clamp(index - 1, 0, Onglets.Count - 1)];
    }

    [RelayCommand]
    private void FermerOngletActif() => FermerOnglet(OngletActif);

    [RelayCommand]
    private void Rechercher()
    {
        OuvrirParCode("articles");
        if (OngletActif is ArticlesViewModel articles)
        {
            articles.RechercherTexte(TexteRecherche);
            TexteRecherche = "";
        }
    }

    [RelayCommand]
    private async Task BasculerTheme()
    {
        await _theme.BasculerAsync();
        OnPropertyChanged(nameof(ThemeSombre));
    }

    [RelayCommand]
    private void Deconnecter() => DeconnexionDemandee?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private async Task ChangerLangue()
    {
        var r = await _services.GetRequiredService<UtilisateurService>().DefinirMaLangueAsync(Traduction.EstArabe ? Traduction.Francais : Traduction.Arabe);
        if (r.Ok) LangueChangee?.Invoke(this, EventArgs.Empty);
        else MessageStatut = r.Erreur ?? "";
    }

    [RelayCommand]
    private void ChangerMotDePasse() => ChangementMotDePasseDemande?.Invoke(this, EventArgs.Empty);

    private async Task SauvegardeQuotidienneAsync()
    {
        try
        {
            if (await _sauvegardes.SauvegardeQuotidienneAsync() is not null)
                MessageStatut = "Sauvegarde automatique du jour effectuée.";
            await MettreAJourDerniereSauvegardeAsync();
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            MessageStatut = $"Sauvegarde automatique impossible : {ex.Message}";
        }
    }

    private async Task MettreAJourDerniereSauvegardeAsync()
    {
        var derniere = _sauvegardes.Lister(await _sauvegardes.LireConfigAsync()).FirstOrDefault();
        DerniereSauvegarde = derniere is null ? Traduction.T("aucune") : derniere.Date.ToString("dd/MM/yyyy HH:mm");
    }

    private bool EstAutorise(ModuleDefinition module) => module.Permission is null || _session.Peut(module.Permission);
}
