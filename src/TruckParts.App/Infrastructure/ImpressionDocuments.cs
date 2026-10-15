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
/// Mise en page des documents (docs/08 §7, docs/11) : documents A4 (facture, BL, devis, proforma, avoir) selon
/// le modèle choisi, tickets 80 mm, relevé de compte et rapport Z. Aperçu dans une fenêtre avec un bouton Imprimer.
/// </summary>
public static class ImpressionDocuments
{
    public const double PointsParMm = 96 / 25.4;
    public static readonly Size A4 = new(210 * PointsParMm, 297 * PointsParMm);
    public const double LargeurTicket = 80 * PointsParMm;
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly NumberFormatInfo Format = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = " " };

    /// <summary>Le contexte du dernier document imprimé, pour le relevé et le rapport Z (fourni par le service d'impression).</summary>
    public static Func<Task<ContexteImpression>>? Contexte { get; set; }

    public static bool EstTicket(TypeDocument type) => type is TypeDocument.Ticket or TypeDocument.RetourConsigne;

    // ---------- Documents de vente ----------

    public static FlowDocument Document(DocumentDetail d, ContexteImpression c, bool duplicata) =>
        EstTicket(d.Type) ? Ticket(d, c, duplicata) : DocumentA4(d, c, duplicata);

    private static FlowDocument DocumentA4(DocumentDetail d, ContexteImpression c, bool duplicata)
    {
        var m = c.Modele;
        var accent = Couleur(m.CouleurPrincipale);
        var compact = m.Modele == "Compact";
        var moderne = m.Modele == "Moderne";
        var taille = Math.Clamp(m.TaillePolice, 7, 14) - (compact ? 1 : 0);
        var doc = PageA4(m, taille);
        var prix = d.Type != TypeDocument.BonLivraison || d.Chiffre;

        if (duplicata) doc.Blocks.Add(Para("DUPLICATA", taille + 4, FontWeights.Bold, TextAlignment.Center, Brushes.Firebrick));

        // En-tête : magasin à gauche (ou à droite), titre du document à l'opposé.
        var entete = Tableau(2, [1.3, 1]);
        var magasin = new List<Block>();
        if (m.AfficherLogo && ImageLogo(c.CheminLogo, compact ? 50 : 70) is { } logo)
            magasin.Add(new BlockUIContainer(logo) { Margin = new Thickness(0, 0, 0, 4) });
        magasin.Add(Para(c.Societe.RaisonSociale, taille + 6, FontWeights.Bold, couleur: moderne ? Brushes.White : accent));
        if (!string.IsNullOrWhiteSpace(m.TexteEntete)) magasin.Add(Para(m.TexteEntete, taille - 1, couleur: moderne ? Brushes.White : null));
        magasin.Add(Para(Joindre(" — ", c.Societe.Adresse, c.Societe.Ville), taille - 1, couleur: moderne ? Brushes.White : null));
        magasin.Add(Para(Joindre(" · ", Prefixe("Tél. ", c.Societe.Telephone), Prefixe("", c.Societe.Telephone2), c.Societe.Email), taille - 1, couleur: moderne ? Brushes.White : null));

        var titre = new List<Block>
        {
            Para(Titre(d.Type, m), taille + 8, FontWeights.Bold, TextAlignment.Right, moderne ? Brushes.White : accent),
            Para($"N° {d.Numero}", taille + 2, FontWeights.SemiBold, TextAlignment.Right, moderne ? Brushes.White : null),
            Para($"Date : {Date(d.DateUtc)}", taille, aligne: TextAlignment.Right, couleur: moderne ? Brushes.White : null),
        };
        if (d.DateEcheanceUtc is { } echeance && d.SensSolde > 0) titre.Add(Para($"Échéance : {Date(echeance)}", taille, aligne: TextAlignment.Right, couleur: moderne ? Brushes.White : null));
        if (d.DateValiditeUtc is { } validite && TypesDocument.EstOffre(d.Type)) titre.Add(Para($"Valable jusqu'au : {Date(validite)}", taille, aligne: TextAlignment.Right, couleur: moderne ? Brushes.White : null));

        var gauche = m.PositionLogo == "Droite" ? titre : magasin;
        var droite = m.PositionLogo == "Droite" ? magasin : titre;
        if (m.PositionLogo == "Droite")
        {
            foreach (var b in gauche.OfType<Paragraph>()) b.TextAlignment = TextAlignment.Left;
            foreach (var b in droite.OfType<Paragraph>()) b.TextAlignment = TextAlignment.Right;
        }
        if (m.PositionLogo == "Centre")
        {
            foreach (var b in magasin) if (b is Paragraph p) p.TextAlignment = TextAlignment.Center;
            doc.Blocks.AddRange(magasin);
            gauche = [];
            foreach (var b in titre.OfType<Paragraph>()) b.TextAlignment = TextAlignment.Center;
            droite = titre;
            entete = Tableau(1, [1]);
        }
        var ligneEntete = new TableRow();
        if (entete.Columns.Count == 2) ligneEntete.Cells.Add(Cellule(gauche));
        ligneEntete.Cells.Add(Cellule(droite));
        entete.RowGroups[0].Rows.Add(ligneEntete);
        if (moderne) entete.Background = accent;
        entete.Padding = new Thickness(0);
        if (moderne) foreach (var cell in ligneEntete.Cells) cell.Padding = new Thickness(10);
        doc.Blocks.Add(entete);

        // Identifiants légaux du magasin (décret 05-468).
        doc.Blocks.Add(Para(Joindre(" · ", Prefixe("RC ", c.Societe.Rc), Prefixe("NIF ", c.Societe.Nif), Prefixe("NIS ", c.Societe.Nis),
            Prefixe("AI ", c.Societe.ArticleImposition), Prefixe("RIB ", c.Societe.Rib), Prefixe("Capital ", c.Societe.CapitalSocial)),
            taille - 1.5, couleur: Brushes.DimGray, marge: new Thickness(0, 4, 0, 8)));

        // Client et références.
        var bloc = Tableau(2, [1.2, 1]);
        var client = new List<Block> { Para("CLIENT", taille - 1, FontWeights.Bold, couleur: accent), Para(d.ClientNom, taille + 1, FontWeights.SemiBold) };
        if (!string.IsNullOrWhiteSpace(d.ClientAdresse)) client.Add(Para(d.ClientAdresse, taille));
        if (!string.IsNullOrWhiteSpace(d.ClientIdentifiants)) client.Add(Para(d.ClientIdentifiants, taille - 1));
        if (d.Vehicule is { } v) client.Add(Para($"Camion : {Joindre(" · ", v.ModeleNom, v.Immatriculation, v.Vin)}", taille - 1));
        var refs = new List<Block> { Para("RÉFÉRENCES", taille - 1, FontWeights.Bold, couleur: accent) };
        if (d.OrigineNumero is not null) refs.Add(Para($"Document d'origine : {d.OrigineNumero}", taille));
        if (d.NumerosRepris.Count > 0) refs.Add(Para($"Documents repris : {string.Join(", ", d.NumerosRepris)}", taille));
        if (d.Paiements.Count > 0) refs.Add(Para($"Paiement : {string.Join(", ", d.Paiements.Select(p => p.ModeLibelle + (p.NumeroCheque is null ? "" : $" n° {p.NumeroCheque}")).Distinct())}", taille));
        else if (d.SensSolde > 0) refs.Add(Para("Paiement : à crédit", taille));
        refs.Add(Para($"Établi par : {d.NomUtilisateur}", taille));
        var ligneClient = new TableRow();
        ligneClient.Cells.Add(Cellule(client, bordure: true));
        ligneClient.Cells.Add(Cellule(refs, bordure: !compact));
        bloc.RowGroups[0].Rows.Add(ligneClient);
        bloc.Margin = new Thickness(0, 0, 0, 10);
        doc.Blocks.Add(bloc);

        // Lignes.
        var colonnes = new List<(string Titre, double Largeur, TextAlignment Alignement, Func<LigneDetail, string> Valeur)>();
        if (m.ColonneCode) colonnes.Add((m.LibelleCode, 1.1, TextAlignment.Left, l => l.Code));
        colonnes.Add((m.LibelleDesignation, 3, TextAlignment.Left, l => l.Designation));
        if (m.ColonneReference) colonnes.Add((m.LibelleReference, 1.3, TextAlignment.Left, l => l.Reference ?? ""));
        if (d.Type == TypeDocument.BonLivraison && m.ColonneEmplacementBL) colonnes.Add(("Empl.", 0.9, TextAlignment.Left, l => l.Emplacement ?? ""));
        colonnes.Add((m.LibelleQuantite, 0.6, TextAlignment.Right, l => Nombre(l.Quantite, 3)));
        if (prix)
        {
            colonnes.Add((m.LibellePrix, 1, TextAlignment.Right, l => Nombre(l.PrixUnitaire, 2)));
            if (m.ColonneRemise && d.Lignes.Any(l => l.RemisePct > 0)) colonnes.Add((m.LibelleRemise, 0.6, TextAlignment.Right, l => l.RemisePct > 0 ? Nombre(l.RemisePct, 2) : ""));
            colonnes.Add((m.LibelleMontant, 1.2, TextAlignment.Right, l => Nombre(l.Total, 2)));
        }
        var table = Tableau(colonnes.Count, colonnes.Select(x => x.Largeur).ToArray());
        table.CellSpacing = 0;
        var titres = new TableRow { Background = moderne || m.Modele == "Classique" ? accent : Brushes.Gainsboro };
        foreach (var col in colonnes)
            titres.Cells.Add(new TableCell(Para(col.Titre, taille - 0.5, FontWeights.Bold, col.Alignement, compact ? Brushes.Black : Brushes.White)) { Padding = new Thickness(4, 3, 4, 3) });
        table.RowGroups[0].Rows.Add(titres);
        var rang = 0;
        foreach (var l in d.Lignes)
        {
            var ligne = new TableRow();
            if (moderne && rang++ % 2 == 1) ligne.Background = new SolidColorBrush(Color.FromRgb(0xF1, 0xF4, 0xF8));
            foreach (var col in colonnes)
                ligne.Cells.Add(new TableCell(Para(col.Valeur(l), taille, aligne: col.Alignement))
                {
                    Padding = new Thickness(4, compact ? 1 : 3, 4, compact ? 1 : 3),
                    BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(0, 0, 0, 0.5),
                });
            table.RowGroups[0].Rows.Add(ligne);
            if (l.ConsigneUnitaire > 0 && prix)
            {
                var consigne = new TableRow();
                consigne.Cells.Add(new TableCell(Para($"   + consigne {l.Code} : {Nombre(l.ConsigneUnitaire, 2)} DA × {Nombre(l.Quantite, 3)} (remboursée au retour de l'ancienne pièce)",
                    taille - 1.5, couleur: Brushes.DimGray)) { ColumnSpan = colonnes.Count, Padding = new Thickness(4, 0, 4, 2) });
                table.RowGroups[0].Rows.Add(consigne);
            }
        }
        doc.Blocks.Add(table);

        // Totaux.
        if (prix)
        {
            var totaux = Tableau(3, [2.2, 1.3, 1]);
            totaux.Margin = new Thickness(0, 8, 0, 0);
            void Total(string libelle, decimal montant, bool fort = false)
            {
                var r = new TableRow();
                r.Cells.Add(new TableCell(new Paragraph()));
                r.Cells.Add(new TableCell(Para(libelle, fort ? taille + 2 : taille, fort ? FontWeights.Bold : FontWeights.Normal, TextAlignment.Right, fort ? accent : null)) { Padding = new Thickness(4, 2, 4, 2) });
                r.Cells.Add(new TableCell(Para($"{Nombre(montant, 2)} DA", fort ? taille + 2 : taille, fort ? FontWeights.Bold : FontWeights.Normal, TextAlignment.Right, fort ? accent : null))
                {
                    Padding = new Thickness(4, 2, 4, 2),
                    BorderBrush = fort ? accent : Brushes.Transparent, BorderThickness = new Thickness(0, fort ? 1 : 0, 0, 0),
                });
                totaux.RowGroups[0].Rows.Add(r);
            }
            if (d.TotalRemise > 0 || d.TotalConsigne > 0) Total("Total", d.TotalBrut);
            if (d.TotalRemise > 0) Total("Remise", -d.TotalRemise);
            if (d.TotalConsigne > 0) Total("Consignes", d.TotalConsigne);
            Total(d.SensSolde < 0 ? "MONTANT DE L'AVOIR" : "NET À PAYER", d.NetAPayer, fort: true);
            if (d.Type == TypeDocument.Facture && d.SensSolde > 0 && d.Paye != 0)
            {
                Total("Déjà payé", Math.Abs(d.Paye));
                Total("Reste à payer", d.Reste);
            }
            doc.Blocks.Add(totaux);

            if (m.MontantEnLettres)
            {
                var nom = d.Type switch
                {
                    TypeDocument.Facture => "la présente facture",
                    TypeDocument.Avoir => "le présent avoir",
                    TypeDocument.Devis => "le présent devis",
                    TypeDocument.Proforma => "la présente facture proforma",
                    _ => "le présent bon",
                };
                var arretee = d.Type is TypeDocument.Facture or TypeDocument.Proforma ? "Arrêtée" : "Arrêté";
                doc.Blocks.Add(Para($"{arretee} {nom} à la somme de : {d.MontantEnLettres}.", taille, FontWeights.SemiBold, marge: new Thickness(0, 8, 0, 0)));
            }
        }

        // Mentions.
        if (d.Type == TypeDocument.Proforma) doc.Blocks.Add(Para("Document sans valeur comptable.", taille, FontWeights.Bold, marge: new Thickness(0, 6, 0, 0)));
        if (!string.IsNullOrWhiteSpace(d.Note)) doc.Blocks.Add(Para(d.Note, taille, marge: new Thickness(0, 6, 0, 0)));
        if (!string.IsNullOrWhiteSpace(m.MentionFiscale)) doc.Blocks.Add(Para(m.MentionFiscale, taille - 0.5, FontWeights.SemiBold, marge: new Thickness(0, 6, 0, 0)));

        if (m.CadreSignature && d.Type is TypeDocument.BonLivraison or TypeDocument.Facture)
        {
            var signatures = Tableau(2, [1, 1]);
            signatures.Margin = new Thickness(0, 14, 0, 0);
            var r = new TableRow();
            r.Cells.Add(Cellule([Para("Le magasin (cachet et signature)", taille - 0.5), Para(" ", taille), Para(" ", taille), Para(" ", taille)], bordure: true));
            r.Cells.Add(Cellule([Para(d.Type == TypeDocument.BonLivraison ? "Reçu par (nom, date, signature)" : "Le client", taille - 0.5), Para(" ", taille), Para(" ", taille), Para(" ", taille)], bordure: true));
            signatures.RowGroups[0].Rows.Add(r);
            doc.Blocks.Add(signatures);
        }
        if (!string.IsNullOrWhiteSpace(m.TexteConditions)) doc.Blocks.Add(Para(m.TexteConditions, taille - 1.5, couleur: Brushes.DimGray, marge: new Thickness(0, 12, 0, 0)));
        if (!string.IsNullOrWhiteSpace(m.TextePied)) doc.Blocks.Add(Para(m.TextePied, taille - 0.5, aligne: TextAlignment.Center, couleur: accent, marge: new Thickness(0, 6, 0, 0)));
        return doc;
    }

    private static FlowDocument Ticket(DocumentDetail d, ContexteImpression c, bool duplicata)
    {
        var m = c.Modele;
        var doc = PageTicket(m);
        if (m.AfficherLogo && ImageLogo(c.CheminLogo, 45) is { } logo)
            doc.Blocks.Add(new BlockUIContainer(logo) { Margin = new Thickness(0, 0, 0, 2) });
        doc.Blocks.Add(Para(c.Societe.RaisonSociale, 12, FontWeights.Bold, TextAlignment.Center));
        doc.Blocks.Add(Para(Joindre(" ", c.Societe.Adresse, c.Societe.Ville), 8, aligne: TextAlignment.Center));
        doc.Blocks.Add(Para(Joindre(" · ", Prefixe("Tél. ", c.Societe.Telephone), Prefixe("NIF ", c.Societe.Nif)), 8, aligne: TextAlignment.Center));
        doc.Blocks.Add(Trait());
        if (duplicata) doc.Blocks.Add(Para("DUPLICATA", 11, FontWeights.Bold, TextAlignment.Center));
        doc.Blocks.Add(Para($"{(d.Type == TypeDocument.RetourConsigne ? m.TitreRetourConsigne : m.TitreTicket)} {d.Numero}", 10, FontWeights.Bold, TextAlignment.Center));
        doc.Blocks.Add(Para($"{DateHeure(d.DateUtc)} · {d.NomUtilisateur}", 8, aligne: TextAlignment.Center));
        if (!d.ClientEstComptoir) doc.Blocks.Add(Para($"Client : {d.ClientNom}", 9, FontWeights.SemiBold));
        doc.Blocks.Add(Trait());
        foreach (var l in d.Lignes)
        {
            doc.Blocks.Add(Para(Joindre(" ", l.Code, l.Designation), 9, FontWeights.SemiBold));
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

    // ---------- Relevé et rapport Z ----------

    public static async void ApercuReleve(Releve r)
    {
        try
        {
            if (Contexte is null) return;
            var c = await Contexte();
            var m = c.Modele;
            var accent = Couleur(m.CouleurPrincipale);
            var doc = PageA4(m, m.TaillePolice);
            doc.Blocks.Add(Para(c.Societe.RaisonSociale, 16, FontWeights.Bold, couleur: accent));
            doc.Blocks.Add(Para(Joindre(" — ", c.Societe.Adresse, c.Societe.Ville, Prefixe("Tél. ", c.Societe.Telephone)), 9));
            doc.Blocks.Add(Para("RELEVÉ DE COMPTE", 18, FontWeights.Bold, TextAlignment.Right, accent));
            doc.Blocks.Add(Para($"Client : {r.ClientNom}", 12, FontWeights.SemiBold));
            doc.Blocks.Add(Para($"Période : {(r.DuUtc is { } du ? Date(du) : "début")} au {(r.AuUtc is { } au ? Date(au.AddDays(-1)) : Date(DateTime.UtcNow))}", 10, marge: new Thickness(0, 0, 0, 8)));
            var table = Tableau(6, [1.1, 1.3, 2.6, 1.1, 1.1, 1.2]);
            var titres = new TableRow { Background = accent };
            foreach (var t in new[] { "Date", "Pièce", "Libellé", "Débit", "Crédit", "Solde" })
                titres.Cells.Add(new TableCell(Para(t, 9.5, FontWeights.Bold, couleur: Brushes.White)) { Padding = new Thickness(4, 3, 4, 3) });
            table.RowGroups[0].Rows.Add(titres);
            var ouverture = new TableRow();
            ouverture.Cells.Add(new TableCell(Para("Solde d'ouverture", 9.5, FontWeights.SemiBold)) { ColumnSpan = 5, Padding = new Thickness(4, 2, 4, 2) });
            ouverture.Cells.Add(new TableCell(Para(Nombre(r.SoldeOuverture, 2), 9.5, FontWeights.SemiBold, TextAlignment.Right)) { Padding = new Thickness(4, 2, 4, 2) });
            table.RowGroups[0].Rows.Add(ouverture);
            foreach (var l in r.Lignes)
            {
                var ligne = new TableRow();
                foreach (var (texte, aligne) in new[]
                {
                    (Date(l.DateUtc), TextAlignment.Left), (l.Piece, TextAlignment.Left), (l.Libelle, TextAlignment.Left),
                    (l.Debit == 0 ? "" : Nombre(l.Debit, 2), TextAlignment.Right), (l.Credit == 0 ? "" : Nombre(l.Credit, 2), TextAlignment.Right),
                    (Nombre(l.Solde, 2), TextAlignment.Right),
                })
                    ligne.Cells.Add(new TableCell(Para(texte, 9.5, aligne: aligne)) { Padding = new Thickness(4, 2, 4, 2), BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(0, 0, 0, 0.5) });
                table.RowGroups[0].Rows.Add(ligne);
            }
            doc.Blocks.Add(table);
            doc.Blocks.Add(Para($"Solde au {(r.AuUtc is { } fin ? Date(fin.AddDays(-1)) : Date(DateTime.UtcNow))} : {Nombre(r.SoldeCloture, 2)} DA", 13, FontWeights.Bold, TextAlignment.Right, accent, new Thickness(0, 10, 0, 6)));
            doc.Blocks.Add(Para($"Ancienneté de ce qui reste dû — 0 à 30 jours : {Nombre(r.Du0a30, 2)} · 31 à 60 : {Nombre(r.Du31a60, 2)} · 61 à 90 : {Nombre(r.Du61a90, 2)} · plus de 90 jours : {Nombre(r.DuPlus90, 2)} DA", 9.5));
            Apercu(doc, $"Relevé — {r.ClientNom}", A4, c.Modele.ImprimanteA4);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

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
        var lecteur = new FlowDocumentReader { ViewingMode = FlowDocumentReaderViewingMode.Page, Document = doc, Zoom = page.Width < 400 ? 140 : 90 };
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

    private static FlowDocument PageA4(ModelesImpression m, double taille) => new()
    {
        PageWidth = A4.Width, PageHeight = A4.Height, ColumnWidth = A4.Width, PagePadding = new Thickness(12 * PointsParMm),
        FontFamily = new FontFamily(string.IsNullOrWhiteSpace(m.Police) ? "Segoe UI" : m.Police), FontSize = taille * 96 / 72,
        Background = Brushes.White, Foreground = Brushes.Black,
    };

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

    private static TableCell Cellule(IEnumerable<Block> blocs, bool bordure = false)
    {
        var cellule = new TableCell { Padding = new Thickness(bordure ? 8 : 0, bordure ? 6 : 0, bordure ? 8 : 0, bordure ? 6 : 0) };
        if (bordure)
        {
            cellule.BorderBrush = Brushes.Silver;
            cellule.BorderThickness = new Thickness(0.8);
        }
        cellule.Blocks.AddRange(blocs);
        return cellule;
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

    private static string Titre(TypeDocument type, ModelesImpression m) => type switch
    {
        TypeDocument.Facture => m.TitreFacture,
        TypeDocument.BonLivraison => m.TitreBonLivraison,
        TypeDocument.Devis => m.TitreDevis,
        TypeDocument.Proforma => m.TitreProforma,
        TypeDocument.Avoir => m.TitreAvoir,
        TypeDocument.Ticket => m.TitreTicket,
        TypeDocument.RetourConsigne => m.TitreRetourConsigne,
        _ => Libelles.Document(type).ToUpperInvariant(),
    };

    private static SolidColorBrush Couleur(string? hex)
    {
        try
        {
            var brosse = new SolidColorBrush((Color)ColorConverter.ConvertFromString(string.IsNullOrWhiteSpace(hex) ? "#185FA5" : hex));
            brosse.Freeze();
            return brosse;
        }
        catch (FormatException)
        {
            return new SolidColorBrush(Color.FromRgb(0x18, 0x5F, 0xA5));
        }
    }

    public static string Nombre(decimal valeur, int decimales) =>
        decimales == 2 ? valeur.ToString("#,0.00", Format) : valeur.ToString("#,0.###", Format);

    private static string Date(DateTime? utc) => utc is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy", Fr) : "";
    private static string DateHeure(DateTime? utc) => utc is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm", Fr) : "";
    private static string Joindre(string separateur, params string?[] parties) => string.Join(separateur, parties.Where(p => !string.IsNullOrWhiteSpace(p)));
    private static string? Prefixe(string prefixe, string? valeur) => string.IsNullOrWhiteSpace(valeur) ? null : prefixe + valeur;
}
