using System.Windows.Documents;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Ventes;

namespace TruckParts.App.ViewModels;

/// <summary>
/// Premier éditeur de documents (docs/11, étape 4) : le gérant choisit un modèle de départ (Classique, Moderne, Compact),
/// la couleur, la police, la place du logo, les titres, les colonnes et leurs noms, les textes, et voit l'aperçu A4 ou ticket.
/// L'éditeur complet (formes, calques, positions libres) arrive à l'étape 4b.
/// </summary>
public sealed partial class ModelesDocumentsViewModel(ParametresService parametres, ServiceImpression impression) : ModuleViewModel
{
    public IReadOnlyList<string> ModelesDepart { get; } = ["Classique", "Moderne", "Compact"];
    public IReadOnlyList<string> Positions { get; } = ["Gauche", "Centre", "Droite"];
    public IReadOnlyList<Choix<string>> ChoixApresVente { get; } =
        [new("Apercu", "Montrer l'aperçu"), new("Direct", "Imprimer directement"), new("Rien", "Ne rien imprimer")];
    public IReadOnlyList<string> Polices { get; } =
        Fonts.SystemFontFamilies.Select(f => f.Source).Order().ToList();
    public IReadOnlyList<string> Couleurs { get; } = ["#185FA5", "#0C447C", "#3B6D11", "#A32D2D", "#854F0B", "#5A2D82", "#1C1F24"];
    public IReadOnlyList<Choix<TypeDocument>> TypesApercu { get; } =
        [new(TypeDocument.Facture, "Facture"), new(TypeDocument.BonLivraison, "Bon de livraison"), new(TypeDocument.Proforma, "Proforma"), new(TypeDocument.Ticket, "Ticket 80 mm")];

    [ObservableProperty] private ModelesImpression _modele = new();
    [ObservableProperty] private Choix<string>? _apresVente;
    [ObservableProperty] private Choix<TypeDocument>? _typeApercu;
    [ObservableProperty] private FlowDocument? _apercu;
    [ObservableProperty] private IReadOnlyList<string> _imprimantes = [];

    public override async Task ChargerAsync()
    {
        Modele = await parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        ApresVente = ChoixApresVente.FirstOrDefault(c => c.Valeur == Modele.ApresVente) ?? ChoixApresVente[0];
        TypeApercu = TypesApercu[0];
        Imprimantes = ImpressionDocuments.Imprimantes();
        await ActualiserAsync();
    }

    partial void OnTypeApercuChanged(Choix<TypeDocument>? value) => _ = ExecuterAsync(ActualiserAsync);

    [RelayCommand]
    private Task Actualiser() => ExecuterAsync(ActualiserAsync);

    [RelayCommand]
    private Task Enregistrer() => ExecuterAsync(async () =>
    {
        Modele.ApresVente = ApresVente?.Valeur ?? "Apercu";
        if (Verifier(await parametres.EnregistrerAsync(ClesParametres.ModelesImpression, Modele), "Modèle enregistré : il s'applique aux prochaines impressions."))
            await ActualiserAsync();
    });

    [RelayCommand]
    private Task Retablir() => ExecuterAsync(async () =>
    {
        if (!Dialogues.Confirmer("Revenir aux réglages d'origine (sans enregistrer tant que vous ne cliquez pas sur « Enregistrer ») ?")) return;
        var imprimanteA4 = Modele.ImprimanteA4;
        var imprimanteTicket = Modele.ImprimanteTicket;
        Modele = new ModelesImpression { ImprimanteA4 = imprimanteA4, ImprimanteTicket = imprimanteTicket };
        ApresVente = ChoixApresVente[0];
        await ActualiserAsync();
    });

    [RelayCommand]
    private void ChoisirCouleur(string? couleur)
    {
        if (couleur is null) return;
        Modele.CouleurPrincipale = couleur;
        OnPropertyChanged(nameof(Modele));
        _ = ExecuterAsync(ActualiserAsync);
    }

    private async Task ActualiserAsync()
    {
        var contexte = await impression.ContexteAsync();
        Apercu = ImpressionDocuments.Document(Exemple(TypeApercu?.Valeur ?? TypeDocument.Facture), contexte with { Modele = Modele }, duplicata: false);
    }

    /// <summary>Document d'exemple pour l'aperçu (rien n'est enregistré).</summary>
    private static DocumentDetail Exemple(TypeDocument type)
    {
        var lignes = new List<LigneDetail>
        {
            new(1, 1, "EMB-430", "Kit d'embrayage Ø430 Renault Premium DXi11", "5001866352", "A-03-2-05", 1, 72_000, 0, 8_000, 72_000, 0, true),
            new(2, 2, "FH-001", "Filtre à huile", "7420541379", "CPT-01-3", 4, 1_250, 10, 0, 4_500, 0, true),
            new(3, 3, "PL-220", "Jeu de plaquettes de frein avant", "21496550", "B-12-1-02", 2, 9_800, 0, 0, 19_600, 0, true),
        };
        var brut = lignes.Sum(l => l.Quantite * l.PrixUnitaire);
        var net = lignes.Sum(l => l.Total) + 8_000;
        return new DocumentDetail(0, type, StatutDocument.Valide, $"{TypesDocument.Prefixe(type)}-{DateTime.Today.Year}-00042", DateTime.UtcNow, 0,
            "Transports Hamdi SARL", "Zone industrielle, Sétif", "RC 19/00-1234567B21 · NIF 001919012345678", false, "admin", true,
            DateTime.UtcNow.Date.AddDays(15), DateTime.UtcNow.Date.AddDays(30), null, null, null, [], brut, brut - lignes.Sum(l => l.Total), 8_000, net,
            TypesDocument.EstVente(type) ? 1 : 0, type == TypeDocument.Ticket ? net : 0, lignes,
            type == TypeDocument.Ticket ? [new PaiementDetail("RG-0001", DateTime.UtcNow, ModePaiement.Especes, net, 1, null, null)] : [],
            0, new Services.Tiers.VehiculeSaisie(null, "12345 116 19", null, null, 2008, "DXi11", null, "Renault Trucks Premium"));
    }
}
