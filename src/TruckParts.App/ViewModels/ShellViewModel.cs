using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>Demande d'ouverture d'un module depuis n'importe quel écran (ex. le tableau de bord).</summary>
public sealed record OuvrirModuleMessage(string Code);

/// <summary>Demande d'ouverture d'un onglet déjà préparé (ex. la fiche d'un article). Réactivé s'il est déjà ouvert.</summary>
public sealed record OuvrirOngletMessage(ModuleViewModel Onglet);

/// <summary>Ferme un onglet (ex. la fiche d'un article après « Enregistrer ») et revient à l'écran d'avant.</summary>
public sealed record FermerOngletMessage(ModuleViewModel Onglet);

/// <summary>Une notification affichée quelques secondes dans le coin de la fenêtre (ex. « Article enregistré. »).</summary>
public sealed record Notification(string Texte, bool EstErreur);

/// <summary>La fenêtre principale : menu, onglets ouverts, barre du haut, palette (Ctrl+K), notifications et barre d'état.</summary>
public sealed partial class ShellViewModel : ObservableObject, IRecipient<OuvrirModuleMessage>, IRecipient<OuvrirOngletMessage>, IRecipient<FermerOngletMessage>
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

        PeutVendre = _session.Peut(Permissions.VentesVendre);
        Palette = new PaletteViewModel(services.GetRequiredService<ArticleService>(), EntreesPalette,
            ChoisirArticle,
            PeutVendre ? a => VendreArticle(a.Id) : null,
            texte => { TexteRecherche = texte; Rechercher(); });

        _minuterieSauvegarde.Tick += async (_, _) => await SauvegardeQuotidienneAsync();
        WeakReferenceMessenger.Default.Register<OuvrirModuleMessage>(this);
        WeakReferenceMessenger.Default.Register<OuvrirOngletMessage>(this);
        WeakReferenceMessenger.Default.Register<FermerOngletMessage>(this);
    }

    public ObservableCollection<SectionNavigation> Sections { get; }
    public ObservableCollection<ModuleViewModel> Onglets { get; } = [];
    public ObservableCollection<Notification> Notifications { get; } = [];
    public PaletteViewModel Palette { get; }
    public bool PeutVendre { get; }

    /// <summary>Code du module affiché : le menu le met en avant.</summary>
    public string? CodeActif => OngletActif?.Code;

    [ObservableProperty] private ModuleViewModel? _ongletActif;
    [ObservableProperty] private string _derniereSauvegarde = "—";
    [ObservableProperty] private string _texteRecherche = "";
    [ObservableProperty] private string _nomSociete = "";
    [ObservableProperty] private bool _menuReduit;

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
        MenuReduit = await _parametres.LirePreferenceAsync(ClesParametres.MenuReduit(AuditService.Poste)) == "oui";
        OuvrirParCode(CatalogueModules.CodeTableauDeBord);
        var societe = await _parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        NomSociete = societe.RaisonSociale;
        await MettreAJourDerniereSauvegardeAsync();
        _minuterieSauvegarde.Start();
        if (GardeLicence.AVerifier() is { } avertissement) Notifier(avertissement, true);
    }

    public void Arreter()
    {
        _minuterieSauvegarde.Stop();
        WeakReferenceMessenger.Default.UnregisterAll(this);
    }

    public void Receive(OuvrirModuleMessage message) => OuvrirParCode(message.Code);

    public void Receive(FermerOngletMessage message) => FermerOnglet(message.Onglet);

    public void Receive(OuvrirOngletMessage message)
    {
        var existant = Onglets.FirstOrDefault(o => o.Code == message.Onglet.Code);
        if (existant is not null)
        {
            OngletActif = existant;
            return;
        }
        Ajouter(message.Onglet);
    }

    [RelayCommand]
    private void Ouvrir(ModuleDefinition? definition)
    {
        if (definition is null || !EstAutorise(definition)) return;

        var existant = Onglets.FirstOrDefault(o => o.Code == definition.Code);
        // Un arrivage déjà validé laisse la place à un nouvel arrivage vierge.
        if (existant is AchatEditeurViewModel { Termine: true })
        {
            FermerOnglet(existant);
            existant = null;
        }
        if (existant is not null)
        {
            OngletActif = existant;
            return;
        }

        ModuleViewModel onglet = definition.TypeViewModel is { } type
            ? (ModuleViewModel)_services.GetRequiredService(type)
            : new ModuleAVenirViewModel(definition);
        // « Nouvel arrivage » : une réception sans commande, prête à saisir.
        if (onglet is AchatEditeurViewModel editeur)
            editeur.Preparer(new TruckParts.Services.Achats.AchatSaisie { Type = TruckParts.Domain.Entities.TypeAchat.Reception }, definition.Titre);
        onglet.Initialiser(definition);
        Ajouter(onglet);
    }

    [RelayCommand]
    private void OuvrirParCode(string? code) =>
        Ouvrir(CatalogueModules.Tous.FirstOrDefault(m => m.Code == code));

    [RelayCommand]
    private void FermerOnglet(ModuleViewModel? onglet)
    {
        if (onglet is null || !onglet.PeutFermer) return;
        var index = Onglets.IndexOf(onglet);
        var etaitActif = OngletActif is null || OngletActif == onglet;
        Onglets.Remove(onglet);
        _historique.Remove(onglet);
        onglet.PropertyChanged -= OngletModifie;
        // Retour à l'écran d'où l'on venait (ex. la liste des articles), sinon à l'onglet voisin.
        if (etaitActif)
            OngletActif = _historique.LastOrDefault(Onglets.Contains)
                ?? (Onglets.Count == 0 ? null : Onglets[Math.Clamp(index - 1, 0, Onglets.Count - 1)]);
    }

    [RelayCommand]
    private void FermerOngletActif() => FermerOnglet(OngletActif);

    // Ordre dans lequel les onglets ont été affichés : le dernier est l'écran d'avant.
    private readonly List<ModuleViewModel> _historique = [];

    partial void OnOngletActifChanged(ModuleViewModel? value)
    {
        if (value is not null)
        {
            _historique.Remove(value);
            _historique.Add(value);
        }
        OnPropertyChanged(nameof(CodeActif));
    }

    /// <summary>Un nouvel onglet : ses messages de succès deviennent des notifications.</summary>
    private void Ajouter(ModuleViewModel onglet)
    {
        onglet.MessageEnNotification = true;
        onglet.PropertyChanged += OngletModifie;
        Onglets.Add(onglet);
        OngletActif = onglet;
        _ = onglet.ChargerEnSecuriteAsync();
    }

    private void OngletModifie(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ModuleViewModel.Message) && sender is ModuleViewModel { MessageEstErreur: false, Message: { Length: > 0 } texte })
            Notifier(texte);
    }

    /// <summary>Affiche une notification ; elle part seule après quelques secondes (plus longtemps pour un long texte ou une erreur).</summary>
    public void Notifier(string texte, bool erreur = false)
    {
        var notification = new Notification(Traduction.T(texte), erreur);
        Notifications.Add(notification);
        while (Notifications.Count > 3) Notifications.RemoveAt(0);
        var duree = Math.Min(erreur ? 12 : 9, 3.5 + texte.Length / 25.0);
        var minuterie = new DispatcherTimer { Interval = TimeSpan.FromSeconds(duree) };
        minuterie.Tick += (_, _) =>
        {
            minuterie.Stop();
            Notifications.Remove(notification);
        };
        minuterie.Start();
    }

    [RelayCommand]
    private void FermerNotification(Notification? notification)
    {
        if (notification is not null) Notifications.Remove(notification);
    }

    // ---------- Palette (Ctrl+K) ----------

    public void OuvrirPalette(string texte) => Palette.Ouvrir(texte);

    [RelayCommand]
    private void AfficherPalette() => Palette.Ouvrir();

    /// <summary>Écrans et actions proposés par la palette (les pièces viennent de la recherche d'articles).</summary>
    private IReadOnlyList<EntreePalette> EntreesPalette()
    {
        string[] suggeres = ["vente-comptoir", "articles", "clients", "factures", "caisse", "reglements"];
        var ecrans = Sections.SelectMany(s => s.Modules).Where(m => m.Disponible)
            .Select(m => new EntreePalette(GenreEntree.Ecran, m.Glyphe, m.Titre, m.Description, () => Ouvrir(m),
                Droite: m.Raccourci, Suggeree: suggeres.Contains(m.Code)));
        var actions = new List<EntreePalette>
        {
            new(GenreEntree.Action, "\uE793", Traduction.T("Thème clair / sombre"), Traduction.T("Change les couleurs de l'écran sur ce poste"),
                () => BasculerThemeCommand.Execute(null), Suggeree: true),
            new(GenreEntree.Action, "\uE8C1", Traduction.T(Traduction.EstArabe ? "Afficher en français" : "Afficher en arabe"),
                Traduction.T("Langue de l'interface pour mon compte"), () => ChangerLangueCommand.Execute(null), Suggeree: true),
            new(GenreEntree.Action, "\uE700", Traduction.T("Réduire / agrandir le menu"), null, BasculerMenu),
            new(GenreEntree.Action, "\uE72E", Traduction.T("Changer mon mot de passe"), null, ChangerMotDePasse),
            new(GenreEntree.Action, "\uE7E8", Traduction.T("Se déconnecter"), null, Deconnecter),
        };
        if (OngletActif is { PeutFermer: true })
            actions.Add(new(GenreEntree.Action, "\uE711", Traduction.T("Fermer l'onglet"), OngletActif.Titre, FermerOngletActif, Droite: "Ctrl+W"));
        return [.. ecrans, .. actions];
    }

    /// <summary>Montre la pièce choisie dans la liste des articles, sans ouvrir sa fiche.</summary>
    private void ChoisirArticle(ArticleResultat article)
    {
        OuvrirParCode("articles");
        if (OngletActif is ArticlesViewModel articles) articles.Choisir(article.Id, article.Code);
    }

    /// <summary>Ajoute une pièce à la vente en comptoir (l'ouvre au besoin).</summary>
    private void VendreArticle(int articleId)
    {
        OuvrirParCode("vente-comptoir");
        WeakReferenceMessenger.Default.Send(new AjouterArticleVenteMessage(articleId));
    }

    [RelayCommand]
    private async Task BasculerMenuReduit()
    {
        MenuReduit = !MenuReduit;
        await _parametres.EnregistrerPreferenceAsync(ClesParametres.MenuReduit(AuditService.Poste), MenuReduit ? "oui" : "non");
    }

    private void BasculerMenu() => BasculerMenuReduitCommand.Execute(null);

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
        else Notifier(r.Erreur ?? "", true);
    }

    [RelayCommand]
    private void ChangerMotDePasse() => ChangementMotDePasseDemande?.Invoke(this, EventArgs.Empty);

    private async Task SauvegardeQuotidienneAsync()
    {
        try
        {
            if (await _sauvegardes.SauvegardeQuotidienneAsync() is not null)
                Notifier("Sauvegarde automatique du jour effectuée.");
            await MettreAJourDerniereSauvegardeAsync();
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Notifier($"Sauvegarde automatique impossible : {ex.Message}", true);
        }
    }

    private async Task MettreAJourDerniereSauvegardeAsync()
    {
        var derniere = _sauvegardes.Lister(await _sauvegardes.LireConfigAsync()).FirstOrDefault();
        DerniereSauvegarde = derniere is null ? Traduction.T("aucune") : derniere.Date.ToString("dd/MM/yyyy HH:mm");
    }

    private bool EstAutorise(ModuleDefinition module) => module.Permission is null || _session.Peut(module.Permission);
}
