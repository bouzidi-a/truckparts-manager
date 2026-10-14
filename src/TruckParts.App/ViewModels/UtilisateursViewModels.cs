using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>Liste des comptes et formulaire de création / modification.</summary>
public sealed partial class UtilisateursViewModel(UtilisateurService utilisateurs) : ModuleViewModel
{
    public ObservableCollection<UtilisateurResume> Liste { get; } = [];
    public ObservableCollection<RoleResume> Roles { get; } = [];

    [ObservableProperty] private UtilisateurResume? _selection;
    [ObservableProperty] private bool _estNouveau = true;
    [ObservableProperty] private string _nomUtilisateur = "";
    [ObservableProperty] private string _nomComplet = "";
    [ObservableProperty] private RoleResume? _role;
    [ObservableProperty] private bool _actif = true;

    /// <summary>Rempli par la vue (PasswordBox) : mot de passe initial ou nouveau mot de passe provisoire.</summary>
    public string MotDePasse { get; set; } = "";

    /// <summary>Demande à la vue de vider la case mot de passe.</summary>
    public event EventHandler? MotDePasseAEffacer;

    public string TitreFormulaire => EstNouveau ? "Nouvel utilisateur" : $"Modifier : {NomUtilisateur}";

    public override async Task ChargerAsync()
    {
        Roles.Clear();
        foreach (var r in await utilisateurs.ListerRolesAsync()) Roles.Add(r);
        await RechargerListeAsync();
        Nouveau();
    }

    partial void OnSelectionChanged(UtilisateurResume? value)
    {
        if (value is null) return;
        EstNouveau = false;
        NomUtilisateur = value.NomUtilisateur;
        NomComplet = value.NomComplet;
        Role = Roles.FirstOrDefault(r => r.Id == value.RoleId);
        Actif = value.Actif;
        EffacerMotDePasse();
        OnPropertyChanged(nameof(TitreFormulaire));
    }

    [RelayCommand]
    private void Nouveau()
    {
        Selection = null;
        EstNouveau = true;
        NomUtilisateur = "";
        NomComplet = "";
        Role = Roles.FirstOrDefault(r => r.Code == RoleCodes.Vendeur);
        Actif = true;
        EffacerMotDePasse();
        OnPropertyChanged(nameof(TitreFormulaire));
    }

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        if (Role is null)
        {
            Erreur("Choisissez un rôle.");
            return;
        }

        if (EstNouveau)
        {
            var login = NomUtilisateur;
            if (!Verifier(await utilisateurs.CreerAsync(login, NomComplet, Role.Id, MotDePasse),
                    "Utilisateur créé. Il choisira son mot de passe à sa première connexion.")) return;
            await RechargerListeAsync();
            Selection = Liste.FirstOrDefault(u => u.NomUtilisateur == AuthService.Normaliser(login));
        }
        else if (Selection is { } choisi)
        {
            if (!Verifier(await utilisateurs.ModifierAsync(choisi.Id, NomComplet, Role.Id, Actif), "Modifications enregistrées.")) return;
            await RechargerListeAsync();
            Selection = Liste.FirstOrDefault(u => u.Id == choisi.Id);
        }
    });

    [RelayCommand]
    private Task ReinitialiserMotDePasse() => ExecuterAsync(async () =>
    {
        if (Selection is not { } choisi) return;
        if (string.IsNullOrEmpty(MotDePasse))
        {
            Erreur("Saisissez d'abord un mot de passe provisoire dans la case « Mot de passe ».");
            return;
        }
        if (!Dialogues.Confirmer($"Remplacer le mot de passe de {choisi.NomComplet} ? Il devra le changer à sa prochaine connexion.")) return;
        if (Verifier(await utilisateurs.ReinitialiserMotDePasseAsync(choisi.Id, MotDePasse),
                "Mot de passe provisoire enregistré. Communiquez-le à l'utilisateur."))
            EffacerMotDePasse();
    });

    private async Task RechargerListeAsync()
    {
        Liste.Clear();
        foreach (var u in await utilisateurs.ListerAsync()) Liste.Add(u);
    }

    private void EffacerMotDePasse()
    {
        MotDePasse = "";
        MotDePasseAEffacer?.Invoke(this, EventArgs.Empty);
    }
}

public sealed partial class CasePermission(PermissionInfo info, bool cochee) : ObservableObject
{
    public PermissionInfo Info { get; } = info;
    [ObservableProperty] private bool _cochee = cochee;
}

/// <summary>Droits de chaque rôle (l'administrateur a toujours tout).</summary>
public sealed partial class RolesViewModel(UtilisateurService utilisateurs) : ModuleViewModel
{
    public ObservableCollection<RoleResume> Roles { get; } = [];
    public ObservableCollection<CasePermission> Cases { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstModifiable))]
    private RoleResume? _roleSelectionne;

    public bool EstModifiable => RoleSelectionne is { EstAdministrateur: false };

    public override async Task ChargerAsync() => await RechargerAsync(null);

    partial void OnRoleSelectionneChanged(RoleResume? value)
    {
        Cases.Clear();
        if (value is null) return;
        foreach (var p in Permissions.Toutes)
            Cases.Add(new CasePermission(p, value.Permissions.Contains(p.Code)));
    }

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        if (RoleSelectionne is not { } role) return;
        var cochees = Cases.Where(c => c.Cochee).Select(c => c.Info.Code).ToList();
        if (Verifier(await utilisateurs.ModifierPermissionsRoleAsync(role.Id, cochees),
                $"Droits du rôle « {role.Nom} » enregistrés. Ils s'appliquent à la prochaine connexion."))
            await RechargerAsync(role.Id);
    });

    private async Task RechargerAsync(int? roleId)
    {
        Roles.Clear();
        foreach (var r in await utilisateurs.ListerRolesAsync()) Roles.Add(r);
        RoleSelectionne = Roles.FirstOrDefault(r => r.Id == roleId) ?? Roles.FirstOrDefault(r => !r.EstAdministrateur);
    }
}
