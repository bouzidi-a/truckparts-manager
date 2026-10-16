using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using TruckParts.App.Infrastructure;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services;

namespace TruckParts.App.ViewModels;

/// <summary>Journal d'audit : recherche par période et par texte.</summary>
public sealed partial class JournalAuditViewModel(AuditService audit) : ModuleViewModel
{
    public ObservableCollection<JournalAudit> Lignes { get; } = [];

    [ObservableProperty] private DateTime? _du = DateTime.Today.AddDays(-7);
    [ObservableProperty] private DateTime? _au = DateTime.Today;
    [ObservableProperty] private string _texte = "";

    public override Task ChargerAsync() => RechercherAsync();

    [RelayCommand]
    private Task Rechercher() => ExecuterAsync(RechercherAsync);

    private async Task RechercherAsync()
    {
        var duUtc = Du?.Date.ToUniversalTime();
        var auUtc = Au?.Date.AddDays(1).ToUniversalTime();
        var resultats = await audit.RechercherAsync(duUtc, auUtc, Texte);
        Lignes.Clear();
        foreach (var l in resultats) Lignes.Add(l);
        Message = resultats.Count == 0 ? "Aucune ligne pour cette recherche." : null;
    }
}

/// <summary>Sauvegardes : dossier, nombre à conserver, sauvegarde manuelle, restauration.</summary>
public sealed partial class SauvegardeViewModel(SauvegardeService sauvegardes, ParametresService parametres) : ModuleViewModel
{
    private SauvegardeConfig _config = new();

    public ObservableCollection<FichierSauvegarde> Fichiers { get; } = [];

    [ObservableProperty] private string _dossier = "";
    [ObservableProperty] private int _nombreAConserver = 30;
    [ObservableProperty] private bool _automatique = true;
    [ObservableProperty] private FichierSauvegarde? _selection;

    public override async Task ChargerAsync()
    {
        _config = await sauvegardes.LireConfigAsync();
        NombreAConserver = _config.NombreAConserver;
        Automatique = _config.Automatique;
        Dossier = sauvegardes.Dossier(_config);
        RechargerFichiers();
    }

    [RelayCommand]
    private void ChoisirDossier()
    {
        var dialogue = new OpenFolderDialog { Title = "Dossier des sauvegardes (idéalement un autre disque ou une clé USB)" };
        if (dialogue.ShowDialog() == true) Dossier = dialogue.FolderName;
    }

    [RelayCommand]
    private Task EnregistrerConfig() => ExecuterAsync(async () =>
    {
        if (NombreAConserver is < 1 or > 365)
        {
            Erreur("Le nombre de sauvegardes à conserver doit être entre 1 et 365.");
            return;
        }
        var nouvelle = new SauvegardeConfig
        {
            Dossier = Dossier,
            NombreAConserver = NombreAConserver,
            Automatique = Automatique,
        };
        if (Verifier(await parametres.EnregistrerAsync(ClesParametres.Sauvegarde, nouvelle), "Réglages des sauvegardes enregistrés."))
        {
            _config = nouvelle;
            RechargerFichiers();
        }
    });

    [RelayCommand]
    private Task SauvegarderMaintenant() => ExecuterAsync(async () =>
    {
        var chemin = await sauvegardes.CreerAsync("manuelle");
        RechargerFichiers();
        Succes($"Sauvegarde créée : {Path.GetFileName(chemin)}");
    });

    [RelayCommand]
    private Task Restaurer() => ExecuterAsync(async () =>
    {
        if (Selection is not { } fichier)
        {
            Erreur("Choisissez d'abord une sauvegarde dans la liste.");
            return;
        }
        if (sauvegardes.SurServeur)
        {
            if (!Dialogues.Confirmer(
                    $"Restaurer la sauvegarde du {fichier.Date:dd/MM/yyyy à HH:mm} sur le serveur ?\n\n" +
                    "Les données de TOUS les postes seront remplacées tout de suite ; tout ce qui a été fait depuis sera perdu " +
                    "(une sauvegarde de sécurité est faite avant).\n\nFermez d'abord l'application sur les autres postes."))
                return;
            if (Verifier(await sauvegardes.RestaurerSurServeurAsync(fichier.Chemin), "Sauvegarde restaurée sur le serveur. L'application redémarre."))
            {
                RechargerFichiers();
                App.Redemarrer();
            }
            return;
        }
        if (!Dialogues.Confirmer(
                $"Restaurer la sauvegarde du {fichier.Date:dd/MM/yyyy à HH:mm} ?\n\n" +
                "Toutes les modifications faites depuis seront perdues. La base actuelle est gardée de côté par sécurité.\n" +
                "La restauration se fera au redémarrage de l'application."))
            return;

        if (!Verifier(await sauvegardes.ProgrammerRestaurationAsync(fichier.Chemin), "Restauration prête : elle sera appliquée au prochain démarrage."))
            return;
        if (Dialogues.Confirmer("Redémarrer l'application maintenant pour appliquer la restauration ?"))
            App.Redemarrer();
    });

    [RelayCommand]
    private void OuvrirDossier()
    {
        var dossier = sauvegardes.Dossier(_config);
        Directory.CreateDirectory(dossier);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dossier}\"") { UseShellExecute = true });
    }

    private void RechargerFichiers()
    {
        Fichiers.Clear();
        foreach (var f in sauvegardes.Lister(_config)) Fichiers.Add(f);
    }
}
