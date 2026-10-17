using System.Globalization;
using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TruckParts.Domain;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Parametres;
using TruckParts.Services.Ventes;

namespace TruckParts.App.Infrastructure;

/// <summary>Ce qu'il faut pour imprimer un document : le magasin, son logo et les réglages du modèle.</summary>
public sealed record ContexteImpression(SocieteInfo Societe, string? CheminLogo, ModelesImpression Modele);

/// <summary>
/// Mise en page des impressions 80 mm (docs/08 §7) : tickets, reçus de paiement et rapport Z, avec un aperçu et un bouton
/// Imprimer. Les documents A4 (facture, BL, devis, proforma, avoir, relevé) suivent les modèles de l'éditeur (<see cref="RenduModele"/>).
/// </summary>
public static class ImpressionDocuments
{
    public const double PointsParMm = 96 / 25.4;
    public static readonly Size A4 = new(210 * PointsParMm, 297 * PointsParMm);
    public const double LargeurTicket = 80 * PointsParMm;
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly NumberFormatInfo Format = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = " " };

    /// <summary>Le magasin et les réglages d'impression, pour le reçu et le rapport Z (fourni par le service d'impression).</summary>
    public static Func<Task<ContexteImpression>>? Contexte { get; set; }

    public static bool EstTicket(TypeDocument type) => type is TypeDocument.Ticket or TypeDocument.RetourConsigne;

    // ---------- Documents de vente ----------

    /// <summary>Ticket 80 mm (ticket de caisse, retour de consigne). Les documents A4 passent par les modèles (<see cref="RenduModele"/>).</summary>
    public static FlowDocument Document(DocumentDetail d, ContexteImpression c, bool duplicata) => Ticket(d, c, duplicata);

    private static FlowDocument Ticket(DocumentDetail d, ContexteImpression c, bool duplicata)
    {
        var m = c.Modele;
        var doc = PageTicket(m);
        if (m.TicketLogo && ImageLogo(c.CheminLogo, 45) is { } logo)
            doc.Blocks.Add(new BlockUIContainer(logo) { Margin = new Thickness(0, 0, 0, 2) });
        doc.Blocks.Add(Para(c.Societe.RaisonSociale, 12, FontWeights.Bold, TextAlignment.Center));
        if (!string.IsNullOrWhiteSpace(m.TicketEntete)) doc.Blocks.Add(Para(m.TicketEntete.Trim(), 8, aligne: TextAlignment.Center));
        if (m.TicketAdresse) doc.Blocks.Add(Para(Joindre(" ", c.Societe.Adresse, c.Societe.Ville), 8, aligne: TextAlignment.Center));
        var contact = Joindre(" · ", m.TicketTelephone ? Prefixe("Tél. ", c.Societe.Telephone) : null, m.TicketNif ? Prefixe("NIF ", c.Societe.Nif) : null);
        if (contact.Length > 0) doc.Blocks.Add(Para(contact, 8, aligne: TextAlignment.Center));
        doc.Blocks.Add(Trait());
        if (duplicata) doc.Blocks.Add(Para("DUPLICATA", 11, FontWeights.Bold, TextAlignment.Center));
        doc.Blocks.Add(Para($"{(d.Type == TypeDocument.RetourConsigne ? m.TitreRetourConsigne : m.TitreTicket)} {d.Numero}", 10, FontWeights.Bold, TextAlignment.Center));
        doc.Blocks.Add(Para(m.TicketVendeur ? $"{DateHeure(d.DateUtc)} · {d.NomUtilisateur}" : DateHeure(d.DateUtc), 8, aligne: TextAlignment.Center));
        if (m.TicketClient && !d.ClientEstComptoir) doc.Blocks.Add(Para($"Client : {d.ClientNom}", 9, FontWeights.SemiBold));
        doc.Blocks.Add(Trait());
        foreach (var l in d.Lignes)
        {
            doc.Blocks.Add(Para(m.TicketCodeArticle ? Joindre(" ", l.Code, l.Designation) : l.Designation, 9, FontWeights.SemiBold));
            var detail = $"{Nombre(l.Quantite, 3)} × {Nombre(l.PrixUnitaire, 2)}" + (l.RemisePct > 0 ? $" − {Nombre(l.RemisePct, 2)} %" : "");
            doc.Blocks.Add(LigneDouble(detail, Nombre(l.Total, 2), 9));
            if (l.ConsigneUnitaire > 0) doc.Blocks.Add(LigneDouble("  + consigne", Nombre(l.ConsigneUnitaire * l.Quantite, 2), 8));
        }
        doc.Blocks.Add(Trait());
        if (d.TotalRemise > 0) doc.Blocks.Add(LigneDouble("Remise", Nombre(-d.TotalRemise, 2), 9));
        if (d.TotalConsigne > 0) doc.Blocks.Add(LigneDouble("Consignes", Nombre(d.TotalConsigne, 2), 9));
        doc.Blocks.Add(LigneDouble(d.SensSolde < 0 ? "À RENDRE" : "TOTAL", $"{Nombre(d.NetAPayer, 2)} DA", 13, FontWeights.Bold));
        foreach (var p in d.Paiements)
            doc.Blocks.Add(LigneDouble(p.ModeLibelle + (p.NumeroCheque is null ? "" : $" n° {p.NumeroCheque}"), Nombre(p.Montant, 2), 9));
        if (d.SensSolde > 0 && d.Reste > 0) doc.Blocks.Add(LigneDouble("Reste à crédit", Nombre(d.Reste, 2), 9, FontWeights.SemiBold));
        if (!string.IsNullOrWhiteSpace(d.Note)) doc.Blocks.Add(Para(d.Note, 8, marge: new Thickness(0, 4, 0, 0)));
        doc.Blocks.Add(Trait());
        if (!string.IsNullOrWhiteSpace(m.PiedTicket)) doc.Blocks.Add(Para(m.PiedTicket, 8, aligne: TextAlignment.Center));
        return doc;
    }

    // ---------- Reçu et rapport Z ----------

    /// <summary>Reçu de paiement (docs/08 §3.13) sur ticket 80 mm : montant, mode, documents payés, nouveau solde.</summary>
    public static async void ApercuRecu(ReglementResume r, decimal nouveauSolde)
    {
        try
        {
            if (Contexte is null) return;
            var c = await Contexte();
            var doc = PageTicket(c.Modele);
            doc.Blocks.Add(Para(c.Societe.RaisonSociale, 12, FontWeights.Bold, TextAlignment.Center));
            doc.Blocks.Add(Para(Joindre(" · ", Prefixe("Tél. ", c.Societe.Telephone), Prefixe("NIF ", c.Societe.Nif)), 8, aligne: TextAlignment.Center));
            doc.Blocks.Add(Trait());
            doc.Blocks.Add(Para($"REÇU DE PAIEMENT {r.Numero}", 10, FontWeights.Bold, TextAlignment.Center));
            doc.Blocks.Add(Para($"{DateHeure(r.DateUtc)} · {r.NomUtilisateur}", 8, aligne: TextAlignment.Center));
            doc.Blocks.Add(Para($"Reçu de : {r.ClientNom}", 9, FontWeights.SemiBold, marge: new Thickness(0, 4, 0, 0)));
            doc.Blocks.Add(LigneDouble(r.ModeLibelle + (r.NumeroCheque is null ? "" : $" n° {r.NumeroCheque}"), $"{Nombre(r.Montant, 2)} DA", 12, FontWeights.Bold));
            if (r.Banque is not null) doc.Blocks.Add(Para($"Banque : {r.Banque}", 8));
            if (r.DateEcheanceUtc is { } echeance) doc.Blocks.Add(Para($"Échéance : {Date(echeance)}", 8));
            doc.Blocks.Add(Para($"Soit : {MontantEnLettres.Ecrire(r.Montant)}", 8, marge: new Thickness(0, 2, 0, 0)));
            if (!string.IsNullOrWhiteSpace(r.Documents)) doc.Blocks.Add(Para($"Pour : {r.Documents}", 8, marge: new Thickness(0, 2, 0, 0)));
            doc.Blocks.Add(Trait());
            doc.Blocks.Add(LigneDouble("Nouveau solde", $"{Nombre(nouveauSolde, 2)} DA", 10, FontWeights.SemiBold));
            doc.Blocks.Add(Para("Signature :", 9, marge: new Thickness(0, 6, 0, 20)));
            Apercu(doc, $"Reçu {r.Numero}", TailleTicket(doc), c.Modele.ImprimanteTicket);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    public static async void ApercuRapportZ(RapportZ z)
    {
        try
        {
            if (Contexte is null) return;
            var c = await Contexte();
            var doc = PageTicket(c.Modele);
            doc.Blocks.Add(Para(c.Societe.RaisonSociale, 12, FontWeights.Bold, TextAlignment.Center));
            doc.Blocks.Add(Para($"RAPPORT DE CAISSE {z.Session.NumeroZ ?? "(provisoire)"}", 10, FontWeights.Bold, TextAlignment.Center));
            doc.Blocks.Add(Para($"Caissier : {z.Session.NomUtilisateur}", 9));
            doc.Blocks.Add(Para($"Ouverture : {DateHeure(z.Session.OuvertureUtc)}", 9));
            if (z.Session.ClotureUtc is { } cloture) doc.Blocks.Add(Para($"Clôture : {DateHeure(cloture)}", 9));
            doc.Blocks.Add(Trait());
            doc.Blocks.Add(LigneDouble("Ventes", z.NombreVentes.ToString(Fr), 9));
            doc.Blocks.Add(LigneDouble("Chiffre d'affaires", Nombre(z.ChiffreAffaires, 2), 9, FontWeights.SemiBold));
            doc.Blocks.Add(Trait());
            foreach (var p in z.ParMode)
            {
                doc.Blocks.Add(LigneDouble($"{p.ModeLibelle} encaissé", Nombre(p.Encaisse, 2), 9));
                if (p.Rembourse > 0) doc.Blocks.Add(LigneDouble($"{p.ModeLibelle} rendu", Nombre(-p.Rembourse, 2), 9));
            }
            doc.Blocks.Add(Trait());
            doc.Blocks.Add(LigneDouble("Fond de caisse", Nombre(z.Session.FondInitial, 2), 9));
            doc.Blocks.Add(LigneDouble("+ Espèces encaissées", Nombre(z.EspecesEncaissees, 2), 9));
            doc.Blocks.Add(LigneDouble("− Espèces rendues", Nombre(z.EspecesRemboursees, 2), 9));
            doc.Blocks.Add(LigneDouble("− Dépenses en espèces", Nombre(z.DepensesEspeces, 2), 9));
            if (z.FournisseursEspeces != 0) doc.Blocks.Add(LigneDouble("− Payé aux fournisseurs", Nombre(z.FournisseursEspeces, 2), 9));
            doc.Blocks.Add(LigneDouble("Espèces attendues", Nombre(z.Attendu, 2), 10, FontWeights.Bold));
            if (z.Session.Compte is { } compte)
            {
                doc.Blocks.Add(LigneDouble("Espèces comptées", Nombre(compte, 2), 10, FontWeights.Bold));
                doc.Blocks.Add(LigneDouble("Écart", Nombre(z.Session.Ecart ?? 0, 2), 11, FontWeights.Bold));
            }
            foreach (var dep in z.Depenses) doc.Blocks.Add(LigneDouble($"Dépense : {dep.Categorie}", Nombre(dep.Montant, 2), 8));
            doc.Blocks.Add(Trait());
            doc.Blocks.Add(Para("Signature du caissier :", 9, marge: new Thickness(0, 4, 0, 24)));
            Apercu(doc, $"Rapport {z.Session.NumeroZ}", TailleTicket(doc), c.Modele.ImprimanteTicket);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    // ---------- Aperçu et impression ----------

    /// <summary>Taille de page d'un document : A4, ou bande de 80 mm de la hauteur du contenu.</summary>
    public static Size TaillePage(FlowDocument doc) => doc.PageWidth < 400 ? TailleTicket(doc) : A4;

    private static Size TailleTicket(FlowDocument doc)
    {
        // Hauteur estimée : environ 15 px par paragraphe + logo + marges (un rouleau se coupe après le texte).
        var hauteur = 40 + doc.Blocks.Sum(b => b is BlockUIContainer ? 60 : b is Paragraph p ? 6 + p.FontSize * 1.35 : 10);
        return new Size(LargeurTicket, Math.Max(hauteur, 200));
    }

    /// <summary>Montre le document dans une fenêtre d'aperçu ; le bouton Imprimer l'envoie à l'imprimante choisie.</summary>
    public static void Apercu(FlowDocument doc, string titre, Size page, string? imprimante, Action? apresImpression = null)
    {
        var lecteur = new FlowDocumentReader { ViewingMode = FlowDocumentReaderViewingMode.Page, Document = doc, Zoom = page.Width < 400 ? 140 : 90, FlowDirection = FlowDirection.LeftToRight };
        Traduction.SetIgnorer(lecteur, true);
        var bouton = new Button { Content = "Imprimer", Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(8) };
        var barre = new DockPanel();
        DockPanel.SetDock(bouton, Dock.Right);
        barre.Children.Add(bouton);
        barre.Children.Add(new TextBlock { Text = $"{titre} — vérifiez puis imprimez.", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
        var contenu = new DockPanel();
        DockPanel.SetDock(barre, Dock.Top);
        contenu.Children.Add(barre);
        contenu.Children.Add(lecteur);
        var fenetre = new Window
        {
            Title = $"{titre} — aperçu",
            Width = page.Width < 400 ? 520 : 940,
            Height = 900,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive),
            Content = contenu,
        };
        bouton.Click += (_, _) =>
        {
            if (Imprimer(doc, titre, page, imprimante, demander: true))
            {
                apresImpression?.Invoke();
                fenetre.Close();
            }
        };
        fenetre.Show();
    }

    /// <summary>Imprime le document (copie de celui affiché). Avec <paramref name="demander"/>, montre la boîte de choix d'imprimante.</summary>
    public static bool Imprimer(FlowDocument doc, string titre, Size page, string? imprimante, bool demander)
    {
        var dialogue = new PrintDialog();
        if (!string.IsNullOrWhiteSpace(imprimante))
        {
            try
            {
                dialogue.PrintQueue = new LocalPrintServer().GetPrintQueue(imprimante);
            }
            catch (PrintQueueException)
            {
                // Imprimante absente : on garde celle par défaut.
            }
        }
        if (demander && dialogue.ShowDialog() != true) return false;

        // On imprime une copie : un FlowDocument affiché dans l'aperçu ne peut pas être paginé ailleurs en même temps.
        var copie = (FlowDocument)XamlReader.Parse(XamlWriter.Save(doc));
        copie.PageWidth = page.Width;
        copie.PageHeight = page.Height;
        copie.ColumnWidth = page.Width;
        var paginateur = ((IDocumentPaginatorSource)copie).DocumentPaginator;
        paginateur.PageSize = page;
        dialogue.PrintDocument(paginateur, titre);
        return true;
    }

    /// <summary>Imprimantes installées sur ce poste (pour les réglages).</summary>
    public static IReadOnlyList<string> Imprimantes()
    {
        try
        {
            return new LocalPrintServer().GetPrintQueues([EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections])
                .Select(q => q.FullName).OrderBy(n => n).ToList();
        }
        catch (Exception ex) when (ex is PrintSystemException or InvalidOperationException)
        {
            return [];
        }
    }

    // ---------- Petits outils de mise en page ----------

    private static FlowDocument PageTicket(ModelesImpression m) => new()
    {
        PageWidth = LargeurTicket, PageHeight = 2000, ColumnWidth = LargeurTicket, PagePadding = new Thickness(3 * PointsParMm, 2 * PointsParMm, 3 * PointsParMm, 4 * PointsParMm),
        FontFamily = new FontFamily(string.IsNullOrWhiteSpace(m.Police) ? "Segoe UI" : m.Police), FontSize = 9 * 96 / 72.0,
        Background = Brushes.White, Foreground = Brushes.Black,
    };

    private static Paragraph Para(string? texte, double taillePoints, FontWeight? graisse = null, TextAlignment aligne = TextAlignment.Left,
        Brush? couleur = null, Thickness? marge = null)
    {
        var p = new Paragraph(new Run(texte ?? "")) { FontSize = taillePoints * 96 / 72, TextAlignment = aligne, Margin = marge ?? new Thickness(0) };
        if (graisse is { } g) p.FontWeight = g;
        if (couleur is not null) p.Foreground = couleur;
        return p;
    }

    private static Block LigneDouble(string gauche, string droite, double taille, FontWeight? graisse = null)
    {
        var t = Tableau(2, [2, 1]);
        var r = new TableRow();
        r.Cells.Add(new TableCell(Para(gauche, taille, graisse)));
        r.Cells.Add(new TableCell(Para(droite, taille, graisse, TextAlignment.Right)));
        t.RowGroups[0].Rows.Add(r);
        t.Margin = new Thickness(0);
        return t;
    }

    private static Block Trait() => new BlockUIContainer(new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(0, 0, 0, 1), Margin = new Thickness(0, 3, 0, 3) });

    private static Table Tableau(int colonnes, double[] largeurs)
    {
        var t = new Table { CellSpacing = 0, Margin = new Thickness(0) };
        for (var i = 0; i < colonnes; i++) t.Columns.Add(new TableColumn { Width = new GridLength(largeurs[i], GridUnitType.Star) });
        t.RowGroups.Add(new TableRowGroup());
        return t;
    }

    private static Image? ImageLogo(string? chemin, double hauteur)
    {
        if (string.IsNullOrWhiteSpace(chemin) || !File.Exists(chemin)) return null;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(chemin);
        image.EndInit();
        image.Freeze();
        return new Image { Source = image, Height = hauteur, HorizontalAlignment = HorizontalAlignment.Left, Stretch = Stretch.Uniform };
    }

    public static string Nombre(decimal valeur, int decimales) =>
        decimales == 2 ? valeur.ToString("#,0.00", Format) : valeur.ToString("#,0.###", Format);

    private static string Date(DateTime? utc) => utc is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy", Fr) : "";
    private static string DateHeure(DateTime? utc) => utc is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm", Fr) : "";
    private static string Joindre(string separateur, params string?[] parties) => string.Join(separateur, parties.Where(p => !string.IsNullOrWhiteSpace(p)));
    private static string? Prefixe(string prefixe, string? valeur) => string.IsNullOrWhiteSpace(valeur) ? null : prefixe + valeur;
}
