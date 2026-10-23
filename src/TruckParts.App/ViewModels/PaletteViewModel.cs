using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TruckParts.App.Infrastructure;
using TruckParts.Domain;
using TruckParts.Services.Catalogue;

namespace TruckParts.App.ViewModels;

public enum GenreEntree { Piece, Ecran, Action }

/// <summary>Une ligne de la palette : une pièce du stock, un écran à ouvrir ou une action.</summary>
public sealed record EntreePalette(
    GenreEntree Genre,
    string Glyphe,
    string Titre,
    string? Detail,
    Action Executer,
    string? Droite = null,
    string? Stock = null,
    string? EtatStock = null,
    Action? Vendre = null,
    bool Suggeree = false)
{
    public string GenreLibelle => Genre switch
    {
        GenreEntree.Piece => Traduction.T("Pièce"),
        GenreEntree.Ecran => Traduction.T("Écran"),
        _ => Traduction.T("Action"),
    };

    public bool PeutVendre => Vendre is not null;
}

/// <summary>
/// Palette de commandes (Ctrl+K) : on tape une référence, un code, un code-barres ou un mot, et on trouve la pièce
/// (avec son stock et son prix), l'écran ou l'action. Entrée ouvre l'écran ou l'action, et pour une pièce la montre choisie
/// dans la liste des articles (sans ouvrir sa fiche) ; Ctrl+Entrée ajoute la pièce à la vente en comptoir.
/// </summary>
public sealed partial class PaletteViewModel(
    ArticleService articles,
    Func<IReadOnlyList<EntreePalette>> fixes,
    Action<ArticleResultat> ouvrirArticle,
    Action<ArticleResultat>? vendreArticle,
    Action<string> toutVoir) : ObservableObject
{
    private CancellationTokenSource? _recherche;

    public ObservableCollection<EntreePalette> Entrees { get; } = [];

    [ObservableProperty] private bool _ouverte;
    [ObservableProperty] private string _texte = "";
    [ObservableProperty] private EntreePalette? _selection;
    [ObservableProperty] private bool _aucunResultat;
    [ObservableProperty] private bool _enRecherche;

    public bool PeutVendre => vendreArticle is not null;

    public void Ouvrir(string texte = "")
    {
        Texte = texte;
        Ouverte = true;
        _ = ActualiserAsync();
    }

    public void Fermer()
    {
        _recherche?.Cancel();
        Ouverte = false;
    }

    public void Deplacer(int sens)
    {
        if (Entrees.Count == 0) return;
        var i = Selection is null ? -1 : Entrees.IndexOf(Selection);
        Selection = Entrees[(i + sens + Entrees.Count) % Entrees.Count];
    }

    /// <summary>Exécute la ligne choisie ; « vendre » (Ctrl+Entrée) ajoute la pièce à la vente en cours.</summary>
    public void Executer(EntreePalette? entree, bool vendre)
    {
        entree ??= Selection;
        if (entree is null) return;
        Fermer();
        if (vendre && entree.Vendre is not null) entree.Vendre();
        else entree.Executer();
    }

    partial void OnTexteChanged(string value) => _ = ActualiserAsync();

    private async Task ActualiserAsync()
    {
        _recherche?.Cancel();
        var annulation = _recherche = new CancellationTokenSource();
        var texte = Texte.Trim();
        var cle = Normalisation.Texte(texte);
        var toutes = fixes();
        var trouvees = cle.Length == 0
            ? toutes.Where(e => e.Suggeree).ToList()
            : toutes.Where(e => Normalisation.Texte($"{e.Titre} {e.Detail}").Contains(cle, StringComparison.Ordinal))
                .OrderByDescending(e => Normalisation.Texte(e.Titre).StartsWith(cle, StringComparison.Ordinal)).Take(6).ToList();

        var pieces = new List<EntreePalette>();
        if (texte.Length >= 2)
        {
            EnRecherche = true;
            try
            {
                await Task.Delay(140, annulation.Token);
                var resultats = await articles.RechercherAsync(new FiltreArticles(texte, Maximum: 6));
                if (annulation.IsCancellationRequested) return;
                pieces.AddRange(resultats.Select(Piece));
                if (resultats.Count > 0)
                    pieces.Add(new EntreePalette(GenreEntree.Action, "",
                        Traduction.EstArabe ? $"عرض كل القطع لـ « {texte} »" : $"Voir tous les articles pour « {texte} »",
                        Traduction.T("Ouvre la liste des articles avec cette recherche"), () => toutVoir(texte)));
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                // Une recherche qui échoue ne doit pas fermer la palette : les écrans et actions restent proposés.
                JournalErreurs.Ecrire(ex);
            }
            finally
            {
                if (!annulation.IsCancellationRequested) EnRecherche = false;
            }
        }
        if (annulation.IsCancellationRequested) return;

        // Un écran dont le titre commence par le texte passe en premier (« cli » → Clients) ; sinon les pièces d'abord.
        var ecranDabord = cle.Length > 0 && trouvees.Any(e => Normalisation.Texte(e.Titre).StartsWith(cle, StringComparison.Ordinal));
        Entrees.Clear();
        foreach (var e in ecranDabord ? trouvees.Concat(pieces) : pieces.Concat(trouvees)) Entrees.Add(e);
        Selection = Entrees.FirstOrDefault();
        AucunResultat = Entrees.Count == 0 && cle.Length > 0;
    }

    private EntreePalette Piece(ArticleResultat a)
    {
        var details = new List<string> { a.Code };
        if (!string.IsNullOrWhiteSpace(a.RefOE)) details.Add($"{Traduction.T("Réf. OE")} {a.RefOE}");
        if (!string.IsNullOrWhiteSpace(a.Marque)) details.Add(a.Marque);
        if (!string.IsNullOrWhiteSpace(a.Emplacement)) details.Add($"{Traduction.T("Empl.")} {a.Emplacement}");
        var etat = a.EnRupture ? "rupture" : a.SousMinimum ? "bas" : "ok";
        return new EntreePalette(GenreEntree.Piece, "", a.Designation, string.Join(" · ", details), () => ouvrirArticle(a),
            Droite: $"{NombreFrancais.Ecrire(a.PrixDetail, true)} DA", Stock: NombreFrancais.Ecrire(a.Stock), EtatStock: etat,
            Vendre: vendreArticle is null ? null : () => vendreArticle(a));
    }
}
