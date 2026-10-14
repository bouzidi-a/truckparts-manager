using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using TruckParts.Domain;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Securite;

namespace TruckParts.App.ViewModels;

/// <summary>Identité du magasin : imprimée sur les factures (RC, NIF, NIS, AI…).</summary>
public sealed partial class SocieteViewModel(ParametresService parametres, SessionUtilisateur session) : ModuleViewModel
{
    [ObservableProperty] private SocieteInfo _societe = new();
    [ObservableProperty] private string? _cheminLogo;
    [ObservableProperty] private string _champsManquants = "";

    public bool PeutModifier => session.Peut(Permissions.ParametresModifier);

    /// <summary>Champs que la facture algérienne doit porter (décret 05-468) et qui sont encore vides.</summary>
    public static List<string> ChampsFactureManquants(SocieteInfo s)
    {
        var manquants = new List<string>();
        if (string.IsNullOrWhiteSpace(s.RaisonSociale)) manquants.Add("raison sociale");
        if (string.IsNullOrWhiteSpace(s.Adresse)) manquants.Add("adresse");
        if (string.IsNullOrWhiteSpace(s.Rc)) manquants.Add("RC");
        if (string.IsNullOrWhiteSpace(s.Nif)) manquants.Add("NIF");
        if (string.IsNullOrWhiteSpace(s.Nis)) manquants.Add("NIS");
        if (string.IsNullOrWhiteSpace(s.ArticleImposition)) manquants.Add("article d'imposition");
        return manquants;
    }

    public override async Task ChargerAsync()
    {
        Societe = await parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        CheminLogo = parametres.CheminImage(Societe.LogoFichier);
        MettreAJourManquants();
    }

    [RelayCommand]
    private void ChoisirLogo()
    {
        var dialogue = new OpenFileDialog
        {
            Title = "Choisir le logo du magasin",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
        };
        if (dialogue.ShowDialog() != true) return;
        try
        {
            Societe.LogoFichier = parametres.ImporterLogo(dialogue.FileName);
            CheminLogo = parametres.CheminImage(Societe.LogoFichier);
            Succes("Logo chargé. Cliquez sur « Enregistrer » pour le garder.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException)
        {
            Erreur(ex.Message);
        }
    }

    [RelayCommand]
    private void RetirerLogo()
    {
        Societe.LogoFichier = null;
        CheminLogo = null;
    }

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        if (Verifier(await parametres.EnregistrerAsync(ClesParametres.Societe, Societe), "Informations du magasin enregistrées."))
            MettreAJourManquants();
    });

    private void MettreAJourManquants() => ChampsManquants = string.Join(", ", ChampsFactureManquants(Societe));
}

public sealed record ChoixRegime(RegimeFiscal Valeur, string Libelle);

/// <summary>Pays, devise et régime fiscal. Cas du magasin : Algérie, sans TVA.</summary>
public sealed partial class FiscaliteViewModel(ParametresService parametres, SessionUtilisateur session) : ModuleViewModel
{
    private FiscaliteInfo _fiscalite = new();

    public IReadOnlyList<ChoixRegime> Regimes { get; } =
    [
        new(RegimeFiscal.SansTva, "Sans TVA — prix définitifs, total et net à payer seulement"),
        new(RegimeFiscal.AvecTva, "Avec TVA — colonnes HT, TVA et TTC"),
    ];

    public bool PeutModifier => session.Peut(Permissions.ParametresModifier);
    public string Pays => _fiscalite.Pays == "DZ" ? "Algérie" : _fiscalite.Pays;
    public string Devise => _fiscalite.Devise;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstAvecTva))]
    private RegimeFiscal _regime;

    [ObservableProperty] private decimal _tauxTva;
    [ObservableProperty] private bool _droitTimbre;
    [ObservableProperty] private string _mentionFiscale = "";

    public bool EstAvecTva => Regime == RegimeFiscal.AvecTva;

    public override async Task ChargerAsync()
    {
        _fiscalite = await parametres.LireAsync<FiscaliteInfo>(ClesParametres.Fiscalite);
        Regime = _fiscalite.Regime;
        TauxTva = _fiscalite.TauxTvaNormal;
        DroitTimbre = _fiscalite.DroitTimbreActif;
        MentionFiscale = _fiscalite.MentionFiscale;
        OnPropertyChanged(nameof(Pays));
        OnPropertyChanged(nameof(Devise));
    }

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        if (TauxTva is < 0 or > 100)
        {
            Erreur("Le taux de TVA doit être compris entre 0 et 100.");
            return;
        }
        var nouvelle = new FiscaliteInfo
        {
            Pays = _fiscalite.Pays,
            Devise = _fiscalite.Devise,
            Regime = Regime,
            TauxTvaNormal = TauxTva,
            DroitTimbreActif = DroitTimbre,
            MentionFiscale = MentionFiscale.Trim(),
        };
        if (Verifier(await parametres.EnregistrerAsync(ClesParametres.Fiscalite, nouvelle), "Paramètres fiscaux enregistrés."))
            _fiscalite = nouvelle;
    });
}
