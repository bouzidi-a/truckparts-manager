using System.Diagnostics;
using System.Globalization;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TruckParts.App.Infrastructure;
using TruckParts.App.ViewModels;
using TruckParts.App.Views;
using TruckParts.Data;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Securite;

namespace TruckParts.App;

public partial class App : Application
{
    private ServiceProvider? _services;
    private FenetrePrincipale? _fenetrePrincipale;
    private bool _deconnexionEnCours;

    public static IServiceProvider Services => ((App)Current)._services
        ?? throw new InvalidOperationException("Les services ne sont pas encore prêts.");

    public App()
    {
        // Dates et nombres au format français (14/10/2026, 19,5) dans toute l'interface,
        // même si Windows est installé en anglais. Fait ici, avant toute méthode async,
        // pour que la culture s'applique à tout le fil d'interface.
        var francais = CultureInfo.GetCultureInfo("fr-FR");
        CultureInfo.DefaultThreadCurrentCulture = francais;
        CultureInfo.DefaultThreadCurrentUICulture = francais;
        CultureInfo.CurrentCulture = francais;
        CultureInfo.CurrentUICulture = francais;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage("fr-FR")));
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            JournalErreurs.Ecrire(args.Exception);
            Dialogues.Erreur($"Une erreur inattendue s'est produite :\n{args.Exception.Message}\n\nLe détail est enregistré dans le journal des erreurs.");
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => JournalErreurs.Ecrire(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => JournalErreurs.Ecrire(args.Exception);

        bool restauree;
        ConfigurationBase config;
        try
        {
            var chemins = AppPaths.ParDefaut();
            // Déjà ouvert sur ce PC : la fenêtre existante passe devant, cette copie s'arrête.
            if (!InstanceUnique.Prendre(chemins.DossierDonnees))
            {
                Shutdown();
                return;
            }
            JournalErreurs.Dossier = chemins.DossierJournaux;
            // PC pas activé : la clé d'activation du vendeur, faite pour ce PC, est demandée avant tout.
            GardeLicence.Demarrer(chemins);
            if ((!Licence.ClePubliqueIntacte() || !Activation.EstActive(chemins))
                && new ActivationWindow(new ActivationViewModel(chemins)).ShowDialog() != true)
            {
                Shutdown();
                return;
            }
            config = ConnexionBase.Lire(chemins);
            // Plusieurs postes : sans serveur, pas de travail possible — on propose de corriger le réglage (ou de réessayer).
            while (config.Mode == ModeBase.Serveur && await ConnexionBase.TesterAsync(config) is { } probleme)
            {
                var reglage = new BaseDonneesViewModel(chemins, config, null,
                    $"Impossible de joindre le serveur du magasin ({config.Hote}).\n{probleme}\n\nQuand c'est réglé, « Enregistrer » pour réessayer.");
                new BaseDonneesWindow(reglage).ShowDialog();
                if (!reglage.Enregistre)
                {
                    Shutdown();
                    return;
                }
                config = ConnexionBase.Lire(chemins);
            }
            restauree = config.Mode == ModeBase.Local && SauvegardeService.AppliquerRestaurationEnAttente(chemins);
            _services = ConfigurerServices(chemins, config);

            var fabrique = _services.GetRequiredService<IDbContextFactory<TruckPartsDbContext>>();
            await Task.Run(() =>
            {
                using var db = fabrique.CreateDbContext();
                DatabaseInitializer.Initialiser(db);
            });
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impossible d'ouvrir la base de données.\n\n{ConnexionBase.Expliquer(ex)}");
            Shutdown(1);
            return;
        }

        await _services.GetRequiredService<ThemeService>().ChargerPreferenceAsync();
        _services.GetRequiredService<ServiceImpression>(); // écoute les demandes d'impression
        if (restauree)
            await _services.GetRequiredService<AuditService>().EnregistrerAsync(AuditActions.RestaurationAppliquee, "Sauvegarde");
        _ = SauvegardeAuDemarrageAsync();
        _ = SynchroniserImagesAsync();

        // Corrections de traduction du magasin, puis langue de la dernière session sur ce poste (fenêtre de connexion).
        Domain.Traductions.AjouterCorrections(System.IO.Path.Combine(_services.GetRequiredService<AppPaths>().DossierDonnees, "traductions_ar.txt"));
        Traduction.Activer(await _services.GetRequiredService<ParametresService>().LirePreferenceAsync(ClesParametres.Langue(AuditService.Poste)));
        await AfficherConnexionAsync();
    }

    /// <summary>Relance l'application (utilisé après avoir programmé une restauration).</summary>
    public static void Redemarrer()
    {
        InstanceUnique.Liberer(); // sinon la nouvelle copie se croirait en double et s'arrêterait
        if (Environment.ProcessPath is { } exe) Process.Start(exe);
        Current.Shutdown();
    }

    /// <summary>Depuis la fenêtre de connexion : changer de base (nouveau poste, serveur déplacé). Redémarre si un réglage est enregistré.</summary>
    public static void ReglerBaseDonnees(Window proprietaire)
    {
        var services = Services;
        var vm = new BaseDonneesViewModel(services.GetRequiredService<AppPaths>(), services.GetRequiredService<ConfigurationBase>(), null);
        new BaseDonneesWindow(vm) { Owner = proprietaire }.ShowDialog();
        if (vm.Enregistre) Redemarrer();
    }

    private static ServiceProvider ConfigurerServices(AppPaths chemins, ConfigurationBase config)
    {
        var services = new ServiceCollection();
        services.AddTruckPartsData(chemins, config);
        services.AddTruckPartsServices();
        services.AddSingleton<ThemeService>();

        services.AddTransient<ShellViewModel>();
        services.AddTransient<TableauDeBordViewModel>();
        services.AddTransient<SocieteViewModel>();
        services.AddTransient<FiscaliteViewModel>();
        services.AddTransient<UtilisateursViewModel>();
        services.AddTransient<RolesViewModel>();
        services.AddTransient<JournalAuditViewModel>();
        services.AddTransient<SauvegardeViewModel>();
        services.AddTransient<ArticlesViewModel>();
        services.AddTransient<FicheArticleViewModel>();
        services.AddTransient<ReferentielsViewModel>();
        services.AddTransient<MouvementsViewModel>();
        services.AddTransient<EmplacementsViewModel>();
        services.AddTransient<EtiquettesViewModel>();
        services.AddTransient<ImportArticlesViewModel>();
        services.AddTransient<ClientsViewModel>();
        services.AddTransient<FicheClientViewModel>();
        services.AddTransient<FournisseursViewModel>();
        services.AddTransient<FicheFournisseurViewModel>();
        services.AddTransient<ImportTiersViewModel>();
        services.AddSingleton<ServiceImpression>();
        services.AddTransient<VenteComptoirViewModel>();
        services.AddTransient<TicketsViewModel>();
        services.AddTransient<DevisViewModel>();
        services.AddTransient<ProformasViewModel>();
        services.AddTransient<BonsLivraisonViewModel>();
        services.AddTransient<FacturesViewModel>();
        services.AddTransient<AvoirsViewModel>();
        services.AddTransient<ReglementsViewModel>();
        services.AddTransient<CaisseViewModel>();
        services.AddTransient<DepensesViewModel>();
        services.AddTransient<ConsignesViewModel>();
        services.AddTransient<ModelesDocumentsViewModel>();
        services.AddTransient<CommandesFournisseursViewModel>();
        services.AddTransient<ReceptionsViewModel>();
        services.AddTransient<FacturesFournisseursViewModel>();
        services.AddTransient<RetoursFournisseursViewModel>();
        services.AddTransient<BonsSortieViewModel>();
        services.AddTransient<AchatEditeurViewModel>();
        services.AddTransient<ReglementsFournisseursViewModel>();
        services.AddTransient<ReapprovisionnementViewModel>();
        services.AddTransient<RapportsViewModel>();
        services.AddTransient<InventairesViewModel>();
        services.AddTransient<RangementViewModel>();
        services.AddTransient<CommandesClientsViewModel>();
        services.AddTransient<FacturesAcompteViewModel>();
        services.AddTransient<GarantiesViewModel>();
        services.AddTransient<RelancesViewModel>();
        services.AddTransient<TransfertsViewModel>();
        services.AddTransient<PosteViewModel>();
        services.AddTransient<MiseEnServiceViewModel>();
        services.AddTransient<CataloguesFournisseursViewModel>();
        return services.BuildServiceProvider();
    }

    /// <summary>Plusieurs postes : envoie et reçoit les images (logo, modèles, photos) en arrière-plan.</summary>
    private async Task SynchroniserImagesAsync()
    {
        try
        {
            await Services.GetRequiredService<ImagesService>().SynchroniserAsync();
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
    }

    private async Task SauvegardeAuDemarrageAsync()
    {
        try
        {
            await Services.GetRequiredService<SauvegardeService>().SauvegardeQuotidienneAsync();
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
        }
    }

    private async Task AfficherConnexionAsync()
    {
        var auth = Services.GetRequiredService<AuthService>();
        var parametres = Services.GetRequiredService<ParametresService>();
        var session = Services.GetRequiredService<SessionUtilisateur>();

        bool connecte;
        if (!await auth.ExisteUtilisateurAsync())
        {
            connecte = new PremierDemarrageWindow(new PremierDemarrageViewModel(auth, parametres)).ShowDialog() == true;
        }
        else
        {
            var connexion = new ConnexionViewModel(auth, parametres);
            await connexion.ChargerAsync();
            connecte = new ConnexionWindow(connexion).ShowDialog() == true;

            if (connecte && connexion.DoitChangerMotDePasse)
            {
                var changer = new ChangerMotDePasseWindow(new ChangerMotDePasseViewModel(auth, obligatoire: true));
                if (changer.ShowDialog() != true)
                {
                    await auth.DeconnecterAsync();
                    await AfficherConnexionAsync();
                    return;
                }
            }
        }

        if (!connecte || !session.EstConnecte)
        {
            Shutdown();
            return;
        }

        await OuvrirFenetrePrincipaleAsync();
    }

    /// <summary>La fenêtre principale, dans la langue de l'utilisateur connecté (aussi après un changement de langue).</summary>
    private async Task OuvrirFenetrePrincipaleAsync()
    {
        var auth = Services.GetRequiredService<AuthService>();
        var session = Services.GetRequiredService<SessionUtilisateur>();
        Traduction.Activer(session.Langue);
        await Services.GetRequiredService<ParametresService>().EnregistrerPreferenceAsync(ClesParametres.Langue(AuditService.Poste), session.Langue);

        var shell = Services.GetRequiredService<ShellViewModel>();
        shell.DeconnexionDemandee += async (_, _) => await DeconnecterAsync();
        shell.LangueChangee += async (_, _) =>
        {
            // Même session, nouvelle fenêtre : tous les écrans se reconstruisent dans la nouvelle langue.
            _deconnexionEnCours = true;
            _fenetrePrincipale?.Close();
            _deconnexionEnCours = false;
            await OuvrirFenetrePrincipaleAsync();
        };
        shell.ChangementMotDePasseDemande += (_, _) =>
            new ChangerMotDePasseWindow(new ChangerMotDePasseViewModel(auth, obligatoire: false)) { Owner = _fenetrePrincipale }.ShowDialog();

        _fenetrePrincipale = new FenetrePrincipale(shell);
        _fenetrePrincipale.Closed += async (_, _) =>
        {
            shell.Arreter();
            if (_deconnexionEnCours) return;
            await auth.DeconnecterAsync();
            Shutdown();
        };
        _fenetrePrincipale.Show();
        await shell.ChargerAsync();
    }

    private async Task DeconnecterAsync()
    {
        _deconnexionEnCours = true;
        _fenetrePrincipale?.Close();
        _fenetrePrincipale = null;
        _deconnexionEnCours = false;
        await Services.GetRequiredService<AuthService>().DeconnecterAsync();
        await AfficherConnexionAsync();
    }
}
