using TruckParts.Domain.Impression;

namespace TruckParts.Services.Impression;

/// <summary>Rectangle en millimètres depuis le coin haut-gauche de la feuille.</summary>
public readonly record struct ZoneMm(double X, double Y, double Largeur, double Hauteur)
{
    public double Droite => X + Largeur;
    public double Bas => Y + Hauteur;

    public ZoneMm Reduire(double marge) =>
        marge <= 0 ? this : new(X + marge, Y + marge, Math.Max(0, Largeur - 2 * marge), Math.Max(0, Hauteur - 2 * marge));
}

public sealed record StyleTexte(
    string Police, double Taille, bool Gras, bool Italique, bool Souligne, string Couleur,
    AlignementTexte Alignement, AlignementVertical Vertical, bool DroiteAGauche,
    bool UneSeuleLigne = false, bool Ajuster = false);

/// <summary>Ce que l'imprimante doit dessiner, en mm : un rendu (WPF, PDF) n'a qu'à suivre ces formes.</summary>
public abstract record Forme(string? ElementId);

public sealed record FormeTexte(ZoneMm Zone, string Texte, StyleTexte Style, int Rotation, string? ElementId) : Forme(ElementId);

public sealed record FormeRectangle(ZoneMm Zone, string? Fond, string? Bordure, double Epaisseur, double Rayon, bool Ellipse, double Opacite, string? ElementId)
    : Forme(ElementId);

public sealed record FormeTrait(double X1, double Y1, double X2, double Y2, string Couleur, double Epaisseur, string? ElementId) : Forme(ElementId);

/// <summary>Image du dossier Images (nom de fichier).</summary>
public sealed record FormeImage(ZoneMm Zone, string Fichier, bool ConserverProportions, double Opacite, string? ElementId) : Forme(ElementId);

public sealed record FormeCode(ZoneMm Zone, string Valeur, bool Qr, string Couleur, string? ElementId) : Forme(ElementId);

public sealed record PageComposee(int Numero, int Total, IReadOnlyList<Forme> Formes, string? FondDePage, double OpaciteFond, IReadOnlyList<string> Filigranes,
    string CouleurFiligrane = "#000000", double OpaciteFiligrane = 0.08, double TailleFiligrane = 90);

/// <summary>Options de composition.</summary>
/// <param name="PourImprimante">Vrai à l'impression : les éléments pré-imprimés et le fond sont omis en mode papier pré-imprimé.</param>
/// <param name="Brouillon">Éditeur : montre aussi les éléments masqués, et les conditions ne cachent rien.</param>
public sealed record OptionsComposition(bool PourImprimante = false, bool Brouillon = false);

/// <summary>
/// Moteur d'impression des modèles A4 (docs/11 §7) : place chaque élément, remplit les variables, découpe le tableau
/// des lignes sur plusieurs pages (avec « À reporter » / « Report » si demandé) et ne met les éléments
/// « dernière page » (totaux, signatures) que sur la dernière. Indépendant de WPF : testable, et l'éditeur, l'aperçu
/// et l'imprimante dessinent exactement les mêmes formes.
/// </summary>
public static class MiseEnPage
{
    /// <summary>Hauteur d'une ligne de texte en mm pour une taille en points (interligne 1,25).</summary>
    public static double HauteurLigneTexte(double taillePoints) => taillePoints * 25.4 / 72 * 1.25;

    public static IReadOnlyList<PageComposee> Composer(ModeleContenu modele, DonneesImpression donnees, OptionsComposition? options = null)
    {
        options ??= new OptionsComposition();
        var page = modele.Page;
        var elements = modele.Elements.Where(e => Actif(e, donnees, options)).ToList();
        var tableau = elements.FirstOrDefault(e => e.Type == TypeElement.Tableau);
        var decoupage = tableau is null ? [new Tranche(0, 0, false, false)] : Decouper(tableau, donnees);
        var total = decoupage.Count;
        var preimprime = options.PourImprimante && page.PapierPreImprime;

        var pages = new List<PageComposee>();
        decimal cumul = 0;
        for (var n = 1; n <= total; n++)
        {
            var tranche = decoupage[n - 1];
            var formes = new List<Forme>();
            string? Valeur(string code) => code switch
            {
                "page" => n.ToString(),
                "pages" => total.ToString(),
                _ => donnees.Valeur(code),
            };
            foreach (var e in elements)
            {
                if (!SurLaPage(e.Visibilite, n, total)) continue;
                if (preimprime && e.Preimprime) continue;
                switch (e.Type)
                {
                    case TypeElement.Texte: Texte(e, page, Valeur, formes); break;
                    case TypeElement.Image: Image(e, Valeur, formes); break;
                    case TypeElement.Rectangle:
                    case TypeElement.Ellipse:
                        formes.Add(new FormeRectangle(Zone(e), Vide(e.Fond), Vide(e.CouleurBordure) ?? (e.EpaisseurBordure > 0 ? page.Couleur : null),
                            e.EpaisseurBordure, e.RayonCoins, e.Type == TypeElement.Ellipse, e.Opacite, e.Id));
                        break;
                    case TypeElement.Ligne:
                        formes.Add(new FormeTrait(e.X, e.Y, e.X + e.Largeur, e.Y + e.Hauteur, Vide(e.Couleur) ?? page.Couleur, Math.Max(e.EpaisseurBordure, 0.1), e.Id));
                        break;
                    case TypeElement.CodeBarres:
                    case TypeElement.CodeQr:
                        var valeurCode = Variables.Remplacer(e.ValeurCode, Valeur, masquerLignesVides: false).Trim();
                        if (valeurCode.Length > 0) formes.Add(new FormeCode(Zone(e), valeurCode, e.Type == TypeElement.CodeQr, Vide(e.Couleur) ?? "#000000", e.Id));
                        break;
                    case TypeElement.Totaux: Totaux(e, page, donnees, Valeur, formes); break;
                    case TypeElement.Tableau when ReferenceEquals(e, tableau):
                        cumul = Tableau(e, page, donnees, tranche, n, cumul, formes);
                        break;
                }
            }
            var filigranes = new List<string>();
            if (!string.IsNullOrWhiteSpace(page.Filigrane)) filigranes.Add(Variables.Remplacer(page.Filigrane, Valeur));
            if (donnees.Duplicata) filigranes.Add("DUPLICATA");
            var fond = preimprime || string.IsNullOrWhiteSpace(page.FondDePage) ? null : page.FondDePage;
            pages.Add(new PageComposee(n, total, formes, fond, page.OpaciteFond, filigranes, page.CouleurFiligrane, page.OpaciteFiligrane, page.TailleFiligrane));
        }
        return pages;
    }

    /// <summary>Zone utile de la page (dans les marges).</summary>
    public static ZoneMm ZoneImprimable(PageModele p) =>
        new(p.MargeGauche, p.MargeHaut, ModeleContenu.LargeurA4 - p.MargeGauche - p.MargeDroite, ModeleContenu.HauteurA4 - p.MargeHaut - p.MargeBas);

    /// <summary>Colonnes affichées et leur largeur réelle (mm), ajustées à la largeur du tableau.</summary>
    public static IReadOnlyList<(ColonneTableau Colonne, double X, double Largeur)> Colonnes(ElementModele tableau, DonneesImpression? donnees)
    {
        var visibles = tableau.Colonnes.Where(c => donnees is null || donnees.Remplit(c.Condition)).ToList();
        var somme = visibles.Sum(c => Math.Max(c.Largeur, 1));
        var resultat = new List<(ColonneTableau, double, double)>();
        var x = tableau.X;
        foreach (var c in visibles)
        {
            var largeur = somme <= 0 ? 0 : Math.Max(c.Largeur, 1) * tableau.Largeur / somme;
            resultat.Add((c, x, largeur));
            x += largeur;
        }
        return resultat;
    }

    // ---------- Découpage du tableau en pages ----------

    /// <summary>Lignes de <see cref="Debut"/> (incluse) à <see cref="Fin"/> (exclue) sur une page, et les sous-totaux à y mettre.</summary>
    private sealed record Tranche(int Debut, int Fin, bool AvecReport, bool AvecAReporter);

    /// <summary>Une ligne affichée : une ligne du document, ou la petite ligne de consigne en dessous.</summary>
    private sealed record Rang(LigneImpression Ligne, bool Consigne);

    private static List<Rang> Rangs(DonneesImpression donnees)
    {
        var rangs = new List<Rang>();
        foreach (var l in donnees.Lignes)
        {
            rangs.Add(new Rang(l, false));
            if (l.AvecConsigne) rangs.Add(new Rang(l, true));
        }
        return rangs;
    }

    /// <summary>Nombre de rangs que le tableau peut contenir sur la page n (sans les sous-totaux).</summary>
    public static int Capacite(ElementModele t, int numeroPage)
    {
        var bas = t.Y + t.Hauteur;
        var haut = numeroPage == 1 ? t.Y : t.YSuite ?? t.Y;
        var hauteurLigne = Math.Max(t.HauteurLigne, 2);
        var capacite = (int)Math.Floor((bas - haut - Math.Max(t.HauteurEntete, 0) + 0.001) / hauteurLigne);
        if (t.MaxLignesParPage > 0) capacite = Math.Min(capacite, t.MaxLignesParPage);
        return Math.Max(capacite, 1);
    }

    private static List<Tranche> Decouper(ElementModele t, DonneesImpression donnees)
    {
        var rangs = Rangs(donnees).Count;
        var tranches = new List<Tranche>();
        var debut = 0;
        var n = 1;
        do
        {
            var capacite = Capacite(t, n);
            var report = t.Report && n > 1;
            if (report) capacite = Math.Max(capacite - 1, 1);
            var fin = debut + capacite;
            var aReporter = false;
            if (fin < rangs && t.Report)
            {
                // Il faut une page de plus : la dernière place va au sous-total « À reporter ».
                fin = Math.Max(fin - 1, debut + 1);
                aReporter = true;
            }
            fin = Math.Min(fin, rangs);
            tranches.Add(new Tranche(debut, fin, report, aReporter));
            debut = fin;
            n++;
        }
        while (debut < rangs && n < 500);
        return tranches;
    }

    // ---------- Éléments ----------

    private static bool Actif(ElementModele e, DonneesImpression donnees, OptionsComposition options)
    {
        if (options.Brouillon) return true;
        if (e.Masque) return false;
        return donnees.Remplit(e.Condition);
    }

    private static bool SurLaPage(VisibilitePage v, int n, int total) => v switch
    {
        VisibilitePage.PremierePage => n == 1,
        VisibilitePage.DernierePage => n == total,
        VisibilitePage.PagesSuivantes => n > 1,
        _ => true,
    };

    private static ZoneMm Zone(ElementModele e) => new(e.X, e.Y, Math.Max(e.Largeur, 0), Math.Max(e.Hauteur, 0));

    private static string? Vide(string? couleur) => string.IsNullOrWhiteSpace(couleur) ? null : couleur.Trim();

    private static StyleTexte Style(ElementModele e, PageModele p, bool uneLigne = false) => new(
        string.IsNullOrWhiteSpace(e.Police) ? p.Police : e.Police!, e.Taille > 0 ? e.Taille : p.TaillePolice, e.Gras, e.Italique, e.Souligne,
        Vide(e.Couleur) ?? p.Couleur, e.Alignement, e.AlignementVertical, e.DroiteAGauche, uneLigne);

    private static void Cadre(ElementModele e, PageModele p, List<Forme> formes)
    {
        if (Vide(e.Fond) is null && e.EpaisseurBordure <= 0) return;
        formes.Add(new FormeRectangle(Zone(e), Vide(e.Fond), e.EpaisseurBordure > 0 ? Vide(e.CouleurBordure) ?? p.Couleur : null,
            e.EpaisseurBordure, e.RayonCoins, false, e.Opacite, e.Id));
    }

    private static void Texte(ElementModele e, PageModele p, Func<string, string?> valeur, List<Forme> formes)
    {
        Cadre(e, p, formes);
        var texte = Variables.Remplacer(e.Texte, valeur, e.MasquerLignesVides);
        if (texte.Length == 0) return;
        formes.Add(new FormeTexte(Zone(e).Reduire(e.Marge), texte, Style(e, p) with { Ajuster = e.AjusterTaille }, e.Rotation, e.Id));
    }

    private static void Image(ElementModele e, Func<string, string?> valeur, List<Forme> formes)
    {
        var fichier = Variables.Remplacer(e.Fichier, valeur, masquerLignesVides: false).Trim();
        if (fichier.Length == 0) return;
        formes.Add(new FormeImage(Zone(e), fichier, e.ConserverProportions, e.Opacite, e.Id));
    }

    private static void Totaux(ElementModele e, PageModele p, DonneesImpression donnees, Func<string, string?> valeur, List<Forme> formes)
    {
        Cadre(e, p, formes);
        var zone = Zone(e).Reduire(e.Marge);
        var style = Style(e, p, uneLigne: true);
        var accent = Vide(e.CouleurBordure) ?? style.Couleur;
        var y = zone.Y;
        var largeurLibelle = zone.Largeur * 0.55;
        foreach (var l in e.LignesTotaux)
        {
            if (!l.Visible || !donnees.Remplit(l.Condition)) continue;
            if (l.SiNonNul && donnees.Montants.TryGetValue(l.Champ, out var m) && m == 0) continue;
            var taille = l.Fort ? style.Taille + 2 : style.Taille;
            var hauteur = HauteurLigneTexte(taille) + 0.8;
            if (y + hauteur > zone.Bas + 0.01) break;
            var s = style with { Taille = taille, Gras = l.Fort || style.Gras, Couleur = l.Fort ? accent : style.Couleur, Alignement = AlignementTexte.Droite, Vertical = AlignementVertical.Milieu };
            if (l.Fort) formes.Add(new FormeTrait(zone.X + largeurLibelle * 0.4, y, zone.Droite, y, accent, 0.3, e.Id));
            formes.Add(new FormeTexte(new ZoneMm(zone.X, y, largeurLibelle - 2, hauteur), Variables.Remplacer(l.Libelle, valeur), s with { Ajuster = true }, 0, e.Id));
            var montant = valeur(l.Champ) ?? "";
            formes.Add(new FormeTexte(new ZoneMm(zone.X + largeurLibelle, y, zone.Largeur - largeurLibelle, hauteur), montant + e.Suffixe, s, 0, e.Id));
            y += hauteur;
        }
    }

    /// <summary>Dessine la tranche de lignes de cette page ; renvoie le cumul des montants à reporter.</summary>
    private static decimal Tableau(ElementModele t, PageModele p, DonneesImpression donnees, Tranche tranche, int n, decimal cumul, List<Forme> formes)
    {
        var colonnes = Colonnes(t, donnees);
        var rangs = Rangs(donnees);
        var style = Style(t, p, uneLigne: true);
        var haut = n == 1 ? t.Y : t.YSuite ?? t.Y;
        var bas = t.Y + t.Hauteur;
        var traits = Vide(t.CouleurTraits) ?? "#C8CDD3";
        var y = haut;
        var marge = 1.2;

        if (Vide(t.Fond) is { } fondTableau)
            formes.Add(new FormeRectangle(new ZoneMm(t.X, haut, t.Largeur, bas - haut), fondTableau, null, 0, 0, false, 1, t.Id));

        // En-tête des colonnes.
        if (t.HauteurEntete > 0)
        {
            var fondEntete = Vide(t.FondEntete);
            if (fondEntete is not null)
                formes.Add(new FormeRectangle(new ZoneMm(t.X, y, t.Largeur, t.HauteurEntete), fondEntete, null, 0, 0, false, 1, t.Id));
            var styleEntete = style with { Gras = t.GrasEntete, Couleur = Vide(t.CouleurEntete) ?? style.Couleur, Vertical = AlignementVertical.Milieu };
            foreach (var (c, x, l) in colonnes)
                // Un titre trop long est réduit pour tenir ; un titre sur deux lignes (français / arabe) est permis.
                formes.Add(new FormeTexte(new ZoneMm(x + marge, y, Math.Max(l - 2 * marge, 0), t.HauteurEntete), c.Titre,
                    styleEntete with { Alignement = c.Alignement, Ajuster = true, UneSeuleLigne = !c.Titre.Contains('\n') }, 0, t.Id));
            y += t.HauteurEntete;
            if (t.Bordures != BorduresTableau.Aucune) formes.Add(new FormeTrait(t.X, y, t.X + t.Largeur, y, traits, 0.25, t.Id));
        }

        var styleLigne = style with { Vertical = AlignementVertical.Milieu };
        var styleSous = style with { Taille = Math.Max(style.Taille - 1.5, 5), Couleur = "#5F6670", Vertical = AlignementVertical.Milieu };
        var styleReport = style with { Gras = true, Alignement = AlignementTexte.Droite, Vertical = AlignementVertical.Milieu };

        if (tranche.AvecReport)
        {
            formes.Add(new FormeTexte(new ZoneMm(t.X + marge, y, t.Largeur - 2 * marge, t.HauteurLigne),
                $"{t.TexteReport} : {FormatImpression.Montant(cumul)}{t.Suffixe}", styleReport, 0, t.Id));
            y += t.HauteurLigne;
            if (t.Bordures != BorduresTableau.Aucune) formes.Add(new FormeTrait(t.X, y, t.X + t.Largeur, y, traits, 0.2, t.Id));
        }

        var alterne = Vide(t.FondAlterne);
        var principal = 0;
        var sousLignes = new List<(double Haut, double Bas)>();
        for (var i = tranche.Debut; i < tranche.Fin; i++)
        {
            var rang = rangs[i];
            if (rang.Consigne)
            {
                var modele = t.TexteConsigne == ElementModele.AncienTexteConsigne ? ElementModele.TexteConsigneParDefaut : t.TexteConsigne;
                var texte = Variables.Remplacer(modele, c => rang.Ligne.Champs.TryGetValue(c, out var v) ? v : null, masquerLignesVides: false);
                sousLignes.Add((y, y + t.HauteurLigne));
                formes.Add(new FormeTexte(new ZoneMm(t.X + marge * 3, y, t.Largeur - 4 * marge, t.HauteurLigne), texte, styleSous, 0, t.Id));
            }
            else
            {
                if (alterne is not null && principal % 2 == 1)
                    formes.Add(new FormeRectangle(new ZoneMm(t.X, y, t.Largeur, t.HauteurLigne), alterne, null, 0, 0, false, 1, t.Id));
                foreach (var (c, x, l) in colonnes)
                {
                    var valeur = rang.Ligne.Champs.TryGetValue(c.Champ, out var v) ? v : "";
                    if (valeur.Length == 0) continue;
                    formes.Add(new FormeTexte(new ZoneMm(x + marge, y, Math.Max(l - 2 * marge, 0), t.HauteurLigne), valeur, styleLigne with { Alignement = c.Alignement }, 0, t.Id));
                }
                cumul += rang.Ligne.Montant;
                principal++;
            }
            y += t.HauteurLigne;
            var suivantEstConsigne = i + 1 < tranche.Fin && rangs[i + 1].Consigne;
            if (t.Bordures is BorduresTableau.Horizontales or BorduresTableau.Grille && !suivantEstConsigne)
                formes.Add(new FormeTrait(t.X, y, t.X + t.Largeur, y, traits, 0.15, t.Id));
        }

        if (tranche.AvecAReporter)
        {
            var yReport = bas - t.HauteurLigne;
            formes.Add(new FormeTrait(t.X, yReport, t.X + t.Largeur, yReport, traits, 0.25, t.Id));
            formes.Add(new FormeTexte(new ZoneMm(t.X + marge, yReport, t.Largeur - 2 * marge, t.HauteurLigne),
                $"{t.TexteAReporter} : {FormatImpression.Montant(cumul)}{t.Suffixe}", styleReport, 0, t.Id));
        }

        // Cadre et séparations verticales : jusqu'en bas de la zone (feuille « à l'ancienne ») sur la grille.
        if (t.Bordures is BorduresTableau.Grille or BorduresTableau.Cadre)
        {
            formes.Add(new FormeRectangle(new ZoneMm(t.X, haut, t.Largeur, bas - haut), null, traits, 0.3, 0, false, 1, t.Id));
            if (t.Bordures == BorduresTableau.Grille)
            {
                // Les séparations s'arrêtent aux lignes qui courent sur toute la largeur (consigne, report).
                var finColonnes = tranche.AvecAReporter ? bas - t.HauteurLigne : bas;
                var coupures = sousLignes.ToList();
                if (tranche.AvecReport)
                {
                    var d = haut + Math.Max(t.HauteurEntete, 0);
                    coupures.Insert(0, (d, d + t.HauteurLigne));
                }
                foreach (var (_, x, _) in colonnes.Skip(1))
                {
                    var debut = haut;
                    foreach (var (h, b) in coupures)
                    {
                        if (h > debut) formes.Add(new FormeTrait(x, debut, x, h, traits, 0.2, t.Id));
                        debut = b;
                    }
                    if (finColonnes > debut) formes.Add(new FormeTrait(x, debut, x, finColonnes, traits, 0.2, t.Id));
                }
            }
        }
        return cumul;
    }
}
