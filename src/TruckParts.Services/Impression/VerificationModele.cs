using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;

namespace TruckParts.Services.Impression;

/// <summary>
/// Un avertissement de l'éditeur (docs/11 §8) : jamais bloquant, le gérant décide.
/// <paramref name="ElementId"/> : l'élément concerné (à sélectionner, ou à ré-afficher s'il est masqué) ;
/// <paramref name="VariableManquante"/> : la variable à ajouter sur la page si on clique sur « Afficher ».
/// </summary>
public sealed record AvertissementModele(string Message, bool Legal, string? ElementId = null, string? VariableManquante = null);

/// <summary>Contrôles à l'enregistrement : mentions obligatoires d'une facture algérienne, et erreurs de mise en page.</summary>
public static class VerificationModele
{
    /// <summary>Ce qu'une facture doit montrer (décret exécutif 05-468) : variable, et comment le dire au gérant.</summary>
    private static readonly (string Variable, string Message)[] MentionsMagasin =
    [
        ("magasin.nom", "Le nom du magasin n'est pas affiché sur la facture."),
        ("magasin.adresse", "L'adresse du magasin n'est pas affichée sur la facture."),
        ("magasin.rc", "Le RC du magasin n'est pas affiché sur la facture."),
        ("magasin.nif", "Le NIF du magasin n'est pas affiché sur la facture."),
        ("magasin.nis", "Le NIS du magasin n'est pas affiché sur la facture."),
        ("magasin.ai", "L'article d'imposition (AI) du magasin n'est pas affiché sur la facture."),
        ("document.numero", "Le numéro de la facture n'est pas affiché."),
        ("document.date", "La date de la facture n'est pas affichée."),
        ("client.nom", "Le nom du client n'est pas affiché sur la facture."),
        ("total.lettres", "Le montant en toutes lettres n'est pas affiché sur la facture."),
    ];

    private static readonly (string Champ, string Message)[] ColonnesObligatoires =
    [
        ("designation", "La colonne « Désignation » n'est pas dans le tableau."),
        ("quantite", "La colonne « Quantité » n'est pas dans le tableau."),
        ("prix", "La colonne « Prix unitaire » n'est pas dans le tableau."),
        ("montant", "La colonne « Montant » n'est pas dans le tableau."),
    ];

    /// <param name="societe">Pour reconnaître un nom ou un NIF tapé en clair au lieu de la variable.</param>
    /// <param name="tailleImage">Taille en pixels d'une image du dossier Images (null si inconnue), pour signaler un logo flou.</param>
    public static IReadOnlyList<AvertissementModele> Verifier(ModeleContenu modele, TypeModele type, SocieteInfo? societe = null,
        Func<string, (int Largeur, int Hauteur)?>? tailleImage = null)
    {
        var resultat = new List<AvertissementModele>();
        var visibles = modele.Elements.Where(e => !e.Masque).ToList();

        if (type is TypeModele.Facture or TypeModele.Avoir or TypeModele.FactureAcompte)
        {
            var textes = string.Join("\n", visibles.Where(e => e.Type == TypeElement.Texte).Select(e => e.Texte));
            var valeursSociete = societe is null ? new Dictionary<string, string>() : DonneesImpression.Exemple(TypeModele.Facture, societe, 1).Valeurs;
            foreach (var (variable, message) in MentionsMagasin)
            {
                if (textes.Contains("{" + variable + "}", StringComparison.Ordinal)) continue;
                if (valeursSociete.TryGetValue(variable, out var v) && variable.StartsWith("magasin.") && v.Length >= 3 && textes.Contains(v, StringComparison.OrdinalIgnoreCase)) continue;
                var masque = modele.Elements.FirstOrDefault(e => e.Masque && e.Type == TypeElement.Texte && e.Texte.Contains("{" + variable + "}", StringComparison.Ordinal));
                resultat.Add(new AvertissementModele(Message(message, type), true, masque?.Id, masque is null ? variable : null));
            }

            var tableau = visibles.FirstOrDefault(e => e.Type == TypeElement.Tableau);
            if (tableau is null)
                resultat.Add(new AvertissementModele(Message("Il n'y a pas de tableau des lignes sur la facture.", type), true));
            else
                foreach (var (champ, message) in ColonnesObligatoires)
                    if (!tableau.Colonnes.Any(c => c.Champ == champ))
                        resultat.Add(new AvertissementModele(message, true, tableau.Id));

            var totaux = visibles.FirstOrDefault(e => e.Type == TypeElement.Totaux);
            if (totaux is null || !totaux.LignesTotaux.Any(l => l.Visible && l.Champ == "total.net"))
                resultat.Add(new AvertissementModele(Message("Le total (net à payer) n'est pas affiché sur la facture.", type), true, totaux?.Id));
        }

        // ----- Mise en page -----
        var zone = MiseEnPage.ZoneImprimable(modele.Page);
        if (modele.Elements.Count(e => e.Type == TypeElement.Tableau && !e.Masque) > 1)
            resultat.Add(new AvertissementModele("Il y a plusieurs tableaux des lignes : seul le premier sera rempli.", false));
        foreach (var e in visibles)
        {
            var nom = string.IsNullOrWhiteSpace(e.Nom) ? e.Type.ToString() : e.Nom;
            var largeur = e.Rotation == 90 ? e.Hauteur : e.Largeur;
            var hauteur = e.Rotation == 90 ? e.Largeur : e.Hauteur;
            if (e.X < zone.X - 0.05 || e.Y < zone.Y - 0.05 || e.X + largeur > zone.Droite + 0.05 || e.Y + hauteur > zone.Bas + 0.05)
                resultat.Add(new AvertissementModele($"« {nom} » sort de la zone imprimable (marges de la page) : il risque d'être coupé.", false, e.Id));

            var taille = e.Taille > 0 ? e.Taille : modele.Page.TaillePolice;
            if (e.Type is TypeElement.Texte or TypeElement.Tableau or TypeElement.Totaux && taille < 7)
                resultat.Add(new AvertissementModele($"Le texte de « {nom} » est très petit ({taille:0.#} pt) : moins de 7 pt se lit mal.", false, e.Id));

            if (e.Type == TypeElement.Tableau)
            {
                var colonnes = e.Colonnes.Count;
                if (colonnes == 0)
                    resultat.Add(new AvertissementModele("Le tableau n'a aucune colonne.", false, e.Id));
                else if (e.Largeur / colonnes < 9 || MiseEnPage.Colonnes(e, null).Any(c => c.Colonne.Champ == "designation" && c.Largeur < 35))
                    resultat.Add(new AvertissementModele("Le tableau est trop étroit pour ses colonnes : la désignation sera coupée.", false, e.Id));
                if (MiseEnPage.Capacite(e, 1) < 3)
                    resultat.Add(new AvertissementModele("Le tableau est trop bas : moins de 3 lignes tiennent sur la première page.", false, e.Id));
            }

            if (e.Type == TypeElement.Image && tailleImage is not null && !string.IsNullOrWhiteSpace(e.Fichier))
            {
                var fichier = e.Fichier == "{magasin.logo}" ? societe?.LogoFichier : e.Fichier;
                if (!string.IsNullOrWhiteSpace(fichier) && tailleImage(fichier) is { } px)
                {
                    // Environ 150 points par pouce au minimum pour une impression nette.
                    var ppp = px.Largeur / (e.Largeur / 25.4);
                    if (ppp < 120)
                        resultat.Add(new AvertissementModele($"L'image « {nom} » a une résolution trop faible ({px.Largeur} × {px.Hauteur} pixels) : elle sera floue à l'impression.", false, e.Id));
                }
            }

            foreach (var variable in Variables.Trouver(e.Texte).Concat(Variables.Trouver(e.ValeurCode)))
                if (!Variables.EstConnue(variable))
                    resultat.Add(new AvertissementModele($"La variable {{{variable}}} de « {nom} » n'existe pas : elle sera imprimée telle quelle.", false, e.Id));
        }
        return resultat;
    }

    private static string Message(string message, TypeModele type) =>
        type == TypeModele.Avoir ? message.Replace("la facture", "l'avoir").Replace("La date de la facture", "La date de l'avoir").Replace("Le numéro de la facture", "Le numéro de l'avoir") : message;
}
