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

/// <summary>Sauvegardes : dossier, nombre à conserver, sauvegarde manuelle, restauration, copie chiffrée hors du magasin.</summary>
public sealed partial class SauvegardeViewModel(SauvegardeService sauvegardes, ParametresService parametres, CopieExterneService copie) : ModuleViewModel
{
    private SauvegardeConfig _config = new();

    // ----- Copie hors du magasin -----
    public ObservableCollection<string> Suggestions { get; } = [];
    [ObservableProperty] private bool _copieActive;
    [ObservableProperty] private string? _dossierCopie;
    [ObservableProperty] private int _nombreCopies = 30;
    [ObservableProperty] private string _etatCopie = "";
    [ObservableProperty] private string? _alerteCopie;
    [ObservableProperty] private bool _phraseConnue;
    [ObservableProperty] private bool _avecSuggestions;
    public string? PhraseNouvelle { get; set; }
    public string? PhraseConfirmation { get; set; }
    public string? PhraseRestauration { get; set; }

    /// <summary>Demande à la vue de vider les champs de phrase secrète.</summary>
    public event EventHandler? PhrasesEffacees;

    private void ChargerCopie()
    {
        var c = copie.Lire();
        CopieActive = c.Active;
        DossierCopie = c.Dossier;
        NombreCopies = c.NombreAConserver;
        PhraseConnue = copie.PhraseConnue;
        AlerteCopie = copie.Alerte();
        EtatCopie = !c.Active ? "Copie hors du magasin désactivée."
            : c.DerniereReussiteUtc is { } d ? $"Dernière copie réussie le {d.ToLocalTime():dd/MM/yyyy à HH:mm} ({c.DernierFichier}) — {copie.Lister().Count} copie(s) dans le dossier."
            : "Aucune copie encore : « Copier maintenant ».";
        Suggestions.Clear();
        foreach (var s in CopieExterneService.Suggestions()) Suggestions.Add(s);
        AvecSuggestions = Suggestions.Count > 0;
    }

    [RelayCommand]
    private void ChoisirDossierCopie()
    {
        var dialogue = new OpenFolderDialog { Title = "Dossier de la copie : Google Drive, OneDrive, clé USB ou partage réseau" };
        if (dialogue.ShowDialog() == true) DossierCopie = Path.Combine(dialogue.FolderName, CopieExterneService.SousDossier);
    }

    [RelayCommand]
    private Task EnregistrerCopie() => ExecuterAsync(async () =>
    {
        if (!string.IsNullOrEmpty(PhraseNouvelle) && PhraseNouvelle != PhraseConfirmation)
        {
            Erreur("Les deux phrases secrètes sont différentes.");
            return;
        }
        if (!Verifier(await copie.ConfigurerAsync(CopieActive, DossierCopie, NombreCopies, PhraseNouvelle),
                CopieActive ? "Copie hors du magasin enregistrée. Notez la phrase secrète sur papier, rangée hors du magasin." : "Copie hors du magasin désactivée."))
            return;
        PhraseNouvelle = PhraseConfirmation = null;
        PhrasesEffacees?.Invoke(this, EventArgs.Empty);
        ChargerCopie();
    });

    /// <summary>Copie tout de suite la dernière sauvegarde (ou en fait une s'il n'y en a pas).</summary>
    [RelayCommand]
    private Task CopierMaintenant() => ExecuterAsync(async () =>
    {
        var derniere = sauvegardes.Lister(_config).FirstOrDefault()?.Chemin ?? await sauvegardes.CreerAsync("manuelle");
        var r = await copie.CopierAsync(derniere);
        ChargerCopie();
        if (!r.Ok) Erreur(r.Erreur!);
        else if (r.Valeur is null) Erreur("Activez d'abord la copie hors du magasin et enregistrez.");
        else Succes($"Copie chiffrée écrite : {r.Valeur}");
    });

    [RelayCommand]
    private Task RestaurerCopie() => ExecuterAsync(async () =>
    {
        if (string.IsNullOrEmpty(PhraseRestauration))
        {
            Erreur("Tapez la phrase secrète des copies avant de choisir le fichier.");
            return;
        }
        var chemin = Dialogues.ChoisirFichier("Copie de sauvegarde chiffrée", $"Copie TruckParts (*{ChiffrementSauvegarde.Extension})|*{ChiffrementSauvegarde.Extension}");
        if (chemin is null) return;
        var r = await copie.DechiffrerAsync(chemin, PhraseRestauration);
        PhraseRestauration = null;
        PhrasesEffacees?.Invoke(this, EventArgs.Empty);
        if (!r.Ok)
        {
            Erreur(r.Erreur!);
            return;
        }
        try
        {
            await RestaurerFichierAsync(r.Valeur!, Path.GetFileName(chemin));
        }
        finally
        {
            File.Delete(r.Valeur!);
        }
    });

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
        ChargerCopie();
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
        ChargerCopie();
        Succes($"Sauvegarde créée : {Path.GetFileName(chemin)}" + (AlerteCopie is { } alerte && CopieActive ? $" — {alerte}" : ""));
    });

    [RelayCommand]
    private Task Restaurer() => ExecuterAsync(async () =>
    {
        if (Selection is not { } fichier)
        {
            Erreur("Choisissez d'abord une sauvegarde dans la liste.");
            return;
        }
        await RestaurerFichierAsync(fichier.Chemin, $"du {fichier.Date:dd/MM/yyyy à HH:mm}");
    });

    /// <summary>Restauration d'un fichier .db (de la liste, ou déchiffré depuis une copie hors du magasin).</summary>
    private async Task RestaurerFichierAsync(string chemin, string libelle)
    {
        if (sauvegardes.SurServeur)
        {
            if (!Dialogues.Confirmer(
                    $"Restaurer la sauvegarde {libelle} sur le serveur ?\n\n" +
                    "Les données de TOUS les postes seront remplacées tout de suite ; tout ce qui a été fait depuis sera perdu " +
                    "(une sauvegarde de sécurité est faite avant).\n\nFermez d'abord l'application sur les autres postes."))
                return;
            if (Verifier(await sauvegardes.RestaurerSurServeurAsync(chemin), "Sauvegarde restaurée sur le serveur. L'application redémarre."))
            {
                RechargerFichiers();
                App.Redemarrer();
            }
            return;
        }
        if (!Dialogues.Confirmer(
                $"Restaurer la sauvegarde {libelle} ?\n\n" +
                "Toutes les modifications faites depuis seront perdues. La base actuelle est gardée de côté par sécurité.\n" +
                "La restauration se fera au redémarrage de l'application."))
            return;

        if (!Verifier(await sauvegardes.ProgrammerRestaurationAsync(chemin), "Restauration prête : elle sera appliquée au prochain démarrage."))
            return;
        if (Dialogues.Confirmer("Redémarrer l'application maintenant pour appliquer la restauration ?"))
            App.Redemarrer();
    }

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
