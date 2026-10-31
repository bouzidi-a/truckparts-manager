using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>Base des petites fenêtres de connexion : erreur affichée et fermeture quand c'est terminé.</summary>
public abstract partial class FenetreDialogueViewModel : ObservableObject
{
    [ObservableProperty] private string? _erreur;
    [ObservableProperty] private bool _occupe;

    public event EventHandler? Terminee;

    protected void Terminer() => Terminee?.Invoke(this, EventArgs.Empty);

    protected async Task ExecuterAsync(Func<Task> action)
    {
        Erreur = null;
        Occupe = true;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Erreur = MessagesErreur.Pour(ex);
        }
        finally
        {
            Occupe = false;
        }
    }
}

public sealed partial class ConnexionViewModel(AuthService auth, ParametresService parametres) : FenetreDialogueViewModel
{
    [ObservableProperty] private string _nomUtilisateur = "";
    [ObservableProperty] private string _nomSociete = "";

    public string MotDePasse { get; set; } = "";
    public bool DoitChangerMotDePasse { get; private set; }

    public async Task ChargerAsync()
    {
        var societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        NomSociete = societe.RaisonSociale;
    }

    [RelayCommand]
    private Task Connecter() => ExecuterAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(NomUtilisateur) || string.IsNullOrEmpty(MotDePasse))
        {
            Erreur = "Saisissez votre nom d'utilisateur et votre mot de passe.";
            return;
        }
        var resultat = await auth.ConnecterAsync(NomUtilisateur, MotDePasse);
        if (!resultat.Ok)
        {
            Erreur = resultat.Erreur;
            return;
        }
        DoitChangerMotDePasse = resultat.DoitChangerMotDePasse;
        Terminer();
    });
}

/// <summary>Premier lancement : création du compte administrateur et du nom du magasin.</summary>
public sealed partial class PremierDemarrageViewModel(AuthService auth, ParametresService parametres) : FenetreDialogueViewModel
{
    [ObservableProperty] private string _nomMagasin = "";
    [ObservableProperty] private string _nomComplet = "";
    [ObservableProperty] private string _nomUtilisateur = "admin";

    public string MotDePasse { get; set; } = "";
    public string Confirmation { get; set; } = "";

    [RelayCommand]
    private Task Creer() => ExecuterAsync(async () =>
    {
        if (MotDePasse != Confirmation)
        {
            Erreur = "Les deux mots de passe ne sont pas identiques.";
            return;
        }
        var resultat = await auth.CreerPremierAdministrateurAsync(NomUtilisateur, NomComplet, MotDePasse);
        if (!resultat.Ok)
        {
            Erreur = resultat.Erreur;
            return;
        }
        if (!string.IsNullOrWhiteSpace(NomMagasin))
        {
            var societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
            societe.RaisonSociale = NomMagasin.Trim();
            await parametres.EnregistrerAsync(ClesParametres.Societe, societe);
        }
        Terminer();
    });
}

public sealed partial class ChangerMotDePasseViewModel(AuthService auth, bool obligatoire) : FenetreDialogueViewModel
{
    public bool Obligatoire { get; } = obligatoire;

    public string Explication => Obligatoire
        ? "Pour votre sécurité, choisissez maintenant votre mot de passe personnel."
        : "Saisissez votre mot de passe actuel puis le nouveau.";

    public string Ancien { get; set; } = "";
    public string Nouveau { get; set; } = "";
    public string Confirmation { get; set; } = "";

    [RelayCommand]
    private Task Valider() => ExecuterAsync(async () =>
    {
        if (Nouveau != Confirmation)
        {
            Erreur = "Les deux nouveaux mots de passe ne sont pas identiques.";
            return;
        }
        var resultat = await auth.ChangerMotDePasseAsync(Ancien, Nouveau);
        if (!resultat.Ok)
        {
            Erreur = resultat.Erreur;
            return;
        }
        Terminer();
    });
}

/// <summary>
/// PC pas encore activé : il affiche son code, à envoyer au vendeur, qui renvoie la clé d'activation de ce PC.
/// </summary>
public sealed partial class ActivationViewModel(TruckParts.Data.AppPaths chemins) : FenetreDialogueViewModel
{
    [ObservableProperty] private string _cle = "";
    [ObservableProperty] private bool _codeCopie;

    public string CodePoste { get; } = Activation.CodePoste();

    [RelayCommand]
    private void CopierCode()
    {
        try
        {
            System.Windows.Clipboard.SetText(CodePoste);
            CodeCopie = true;
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex); // presse-papiers occupé par un autre programme : le code reste lisible à l'écran
        }
    }

    [RelayCommand]
    private void Activer()
    {
        Erreur = null;
        if (string.IsNullOrWhiteSpace(Cle))
        {
            Erreur = "Collez la clé d'activation reçue du vendeur.";
            return;
        }
        if (!Activation.Activer(chemins, Cle))
        {
            Erreur = "Cette clé n'est pas valable pour ce PC. Vérifiez qu'elle a été faite pour le code affiché ci-dessus, et collez-la en entier.";
            return;
        }
        Terminer();
    }
}
