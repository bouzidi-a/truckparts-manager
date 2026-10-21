using CommunityToolkit.Mvvm.ComponentModel;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;

namespace TruckParts.App.ViewModels;

/// <summary>Base de chaque onglet : titre, message de retour (succès / erreur), chargement.</summary>
public abstract partial class ModuleViewModel : ObservableObject
{
    public string Code { get; private set; } = "";
    public string Titre { get; private set; } = "";
    public string Glyphe { get; private set; } = "";
    public virtual bool PeutFermer => true;

    [ObservableProperty] private string? _message;
    [ObservableProperty] private bool _messageEstErreur;
    [ObservableProperty] private bool _occupe;

    /// <summary>Vrai dans un onglet de la fenêtre principale : un succès s'y affiche en notification, pas en bandeau.</summary>
    [ObservableProperty] private bool _messageEnNotification;

    public void Initialiser(ModuleDefinition definition)
    {
        Code = definition.Code;
        Titre = Traduction.T(definition.Titre);
        Glyphe = definition.Glyphe;
    }

    public virtual Task ChargerAsync() => Task.CompletedTask;

    /// <summary>Change le titre de l'onglet (ex. après l'enregistrement d'un nouvel article).</summary>
    protected void Renommer(string titre)
    {
        Titre = Traduction.T(titre);
        OnPropertyChanged(nameof(Titre));
    }

    /// <summary>Charge l'onglet sans jamais laisser une erreur faire planter l'application.</summary>
    public Task ChargerEnSecuriteAsync() => ExecuterAsync(ChargerAsync);

    protected void Succes(string message)
    {
        MessageEstErreur = false;
        Message = Traduction.T(message);
    }

    protected void Erreur(string message)
    {
        MessageEstErreur = true;
        Message = Traduction.T(message);
    }

    protected bool Verifier(Resultat resultat, string messageSucces)
    {
        if (resultat.Ok) Succes(messageSucces);
        else Erreur(resultat.Erreur ?? "L'opération a échoué.");
        return resultat.Ok;
    }

    protected async Task ExecuterAsync(Func<Task> action)
    {
        Occupe = true;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Erreur(MessagesErreur.Pour(ex));
        }
        finally
        {
            Occupe = false;
        }
    }
}

/// <summary>Module prévu mais pas encore construit : explique ce qu'il fera et à quelle étape.</summary>
public sealed class ModuleAVenirViewModel(ModuleDefinition definition) : ModuleViewModel
{
    public ModuleDefinition Definition { get; } = definition;
}
