using System.Windows.Documents;
using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.ViewModels;
using TruckParts.Domain.Entities;
using TruckParts.Domain.Impression;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Achats;
using TruckParts.Services.Impression;
using TruckParts.Services.Ventes;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Imprime les documents à la demande (bouton Imprimer) et après chaque vente au comptoir selon le réglage
/// « Après une vente » : aperçu, impression directe sur l'imprimante choisie, ou rien. Compte les impressions (DUPLICATA).
/// Les documents A4 suivent les modèles dessinés par le gérant (docs/11) ; une réimpression reprend la version du modèle
/// de la première impression. Les tickets 80 mm restent sur leur mise en page simple.
/// </summary>
public sealed class ServiceImpression : IRecipient<ImprimerDocumentMessage>, IRecipient<DocumentValideMessage>, IRecipient<ImprimerReleveMessage>,
    IRecipient<ImprimerAchatMessage>, IRecipient<ImprimerPreparationMessage>, IRecipient<ImprimerGarantieMessage>, IRecipient<ImprimerRelanceMessage>, IRecipient<ImprimerTransfertMessage>
{
    private readonly VenteService _ventes;
    private readonly ParametresService _parametres;
    private readonly ModeleService _modeles;
    private readonly TimeProvider _horloge;
    private readonly AchatService _achats;
    private readonly Services.Stock.RangementService _rangement;
    private readonly GarantieService _garanties;
    private readonly RelanceService _relances;
    private readonly Services.Stock.TransfertService _transferts;

    public ServiceImpression(VenteService ventes, ParametresService parametres, ModeleService modeles, TimeProvider horloge, AchatService achats,
        Services.Stock.RangementService rangement, GarantieService garanties, RelanceService relances,
        Services.Stock.TransfertService transferts)
    {
        _transferts = transferts;
        _garanties = garanties;
        _relances = relances;
        _achats = achats;
        _rangement = rangement;
        _ventes = ventes;
        _parametres = parametres;
        _modeles = modeles;
        _horloge = horloge;
        ImpressionDocuments.Contexte = ContexteAsync;
        WeakReferenceMessenger.Default.Register<ImprimerDocumentMessage>(this);
        WeakReferenceMessenger.Default.Register<DocumentValideMessage>(this);
        WeakReferenceMessenger.Default.Register<ImprimerReleveMessage>(this);
        WeakReferenceMessenger.Default.Register<ImprimerAchatMessage>(this);
        WeakReferenceMessenger.Default.Register<ImprimerPreparationMessage>(this);
        WeakReferenceMessenger.Default.Register<ImprimerGarantieMessage>(this);
        WeakReferenceMessenger.Default.Register<ImprimerRelanceMessage>(this);
        WeakReferenceMessenger.Default.Register<ImprimerTransfertMessage>(this);
    }

    public async Task<ContexteImpression> ContexteAsync()
    {
        var societe = await _parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        var modele = await _parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        return new ContexteImpression(societe, _parametres.CheminImage(societe.LogoFichier), modele);
    }

    /// <summary>Chemin complet d'une image des modèles (dossier Images).</summary>
    public string? CheminImage(string fichier) => string.IsNullOrWhiteSpace(fichier) ? null : _modeles.CheminImage(fichier);

    public static TypeModele? TypeModeleDe(TypeDocument type) => type switch
    {
        TypeDocument.Facture => TypeModele.Facture,
        TypeDocument.BonLivraison => TypeModele.BonLivraison,
        TypeDocument.Devis => TypeModele.Devis,
        TypeDocument.Proforma => TypeModele.Proforma,
        TypeDocument.Avoir => TypeModele.Avoir,
        TypeDocument.CommandeClient => TypeModele.CommandeClient,
        TypeDocument.FactureAcompte => TypeModele.FactureAcompte,
        _ => null,
    };

    public void Receive(ImprimerDocumentMessage message) => _ = ImprimerAsync(message.DocumentId, "Apercu");

    public void Receive(DocumentValideMessage message)
    {
        if (message.DepuisComptoir) _ = ImprimerAsync(message.DocumentId, null);
    }

    public void Receive(ImprimerReleveMessage message) => _ = ReleveAsync(message.Releve);

    public void Receive(ImprimerAchatMessage message) => _ = AchatAsync(message.DocumentId);

    public void Receive(ImprimerPreparationMessage message) => _ = PreparationAsync(message.DocumentId);

    public void Receive(ImprimerGarantieMessage message) => _ = GarantieAsync(message.CertificatId);

    public void Receive(ImprimerRelanceMessage message) => _ = RelanceAsync(message.RelanceId);

    public void Receive(ImprimerTransfertMessage message) => _ = TransfertAsync(message.BonId);

    private async Task TransfertAsync(int id)
    {
        try
        {
            var b = await _transferts.LireAsync(id);
            if (b is null) return;
            var contexte = await ContexteAsync();
            var donnees = DonneesImpression.Depuis(b, contexte.Societe);
            var choix = await ChoixAsync(TypeModele.BonTransfert, b.ModeleVersionId);
            ApercuA4.Afficher($"Bon de transfert {b.Numero}", choix, 0, (x, imprimante) => Construire(x.Modele.Contenu, donnees, imprimante, null), contexte.Modele.ImprimanteA4,
                x => _ = _transferts.NoterImpressionAsync(id, x.Modele.VersionId), donnees.Duplicata ? "Réimpression : DUPLICATA" : null);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    private async Task GarantieAsync(int id)
    {
        try
        {
            var c = await _garanties.LireAsync(id);
            if (c is null) return;
            var contexte = await ContexteAsync();
            var donnees = DonneesImpression.Depuis(c, contexte.Societe);
            var choix = await ChoixAsync(TypeModele.CertificatGarantie, c.ModeleVersionId);
            ApercuA4.Afficher($"Certificat {c.Numero}", choix, 0, (x, imprimante) => Construire(x.Modele.Contenu, donnees, imprimante, null), contexte.Modele.ImprimanteA4,
                x => _ = _garanties.NoterImpressionAsync(id, x.Modele.VersionId), donnees.Duplicata ? "Réimpression : DUPLICATA" : null);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    private async Task RelanceAsync(int id)
    {
        try
        {
            var l = await _relances.LettreAsync(id);
            if (l is null) return;
            var contexte = await ContexteAsync();
            var donnees = DonneesImpression.Depuis(l, contexte.Societe);
            var choix = await ChoixAsync(TypeModele.LettreRelance, l.ModeleVersionId);
            ApercuA4.Afficher($"{l.Objet} — {l.Relance.ClientNom}", choix, 0, (x, imprimante) => Construire(x.Modele.Contenu, donnees, imprimante, null), contexte.Modele.ImprimanteA4,
                x => _ = _relances.NoterImpressionAsync(id, x.Modele.VersionId));
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    private async Task PreparationAsync(int documentId)
    {
        try
        {
            var bon = await _rangement.BonPreparationAsync(documentId);
            if (bon is null) return;
            var contexte = await ContexteAsync();
            var (modele, donnees) = Services.Rapports.ExportRapport.PourImpression(bon, contexte.Societe);
            var choix = new ChoixApercu(bon.Titre, new ModelePourImpression(0, bon.Titre, modele));
            ApercuA4.Afficher(bon.Titre, [choix], 0, (c, imprimante) => Construire(c.Modele.Contenu, donnees, imprimante, null), contexte.Modele.ImprimanteA4);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    public static TypeModele TypeModeleDe(TypeAchat type) => type switch
    {
        TypeAchat.Commande => TypeModele.BonCommande,
        TypeAchat.Retour => TypeModele.RetourFournisseur,
        TypeAchat.Sortie => TypeModele.BonSortie,
        // Une facture fournisseur s'imprime comme une réception (ce qui est entré et ce qui est dû).
        _ => TypeModele.BonReception,
    };

    /// <summary>Bon de commande, de réception, de retour ou de sortie, selon son modèle A4 (version gardée à la réimpression).</summary>
    private async Task AchatAsync(int documentId)
    {
        try
        {
            var detail = await _achats.LireAsync(documentId);
            if (detail is null) return;
            var contexte = await ContexteAsync();
            var donnees = DonneesImpression.Depuis(detail, contexte.Societe);
            var calibration = (await _parametres.LireAsync<CalibrationImpression>(ClesParametres.CalibrationImpression)).Pour(contexte.Modele.ImprimanteA4);
            var choix = await ChoixAsync(TypeModeleDe(detail.Type), detail.ModeleVersionId);
            ApercuA4.Afficher($"{detail.TypeLibelle} {detail.Numero}", choix, 0, (c, imprimante) => Construire(c.Modele.Contenu, donnees, imprimante, calibration),
                contexte.Modele.ImprimanteA4, c => _ = _achats.NoterImpressionAsync(documentId, c.Modele.VersionId),
                donnees.Duplicata ? "Réimpression : DUPLICATA" : null);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    /// <summary>Document A4 d'un modèle, prêt pour l'aperçu ou l'imprimante (calibrage et papier pré-imprimé).</summary>
    public FixedDocument Construire(ModeleContenu modele, DonneesImpression donnees, bool pourImprimante, CalibrationImprimante? calibration)
    {
        var pages = MiseEnPage.Composer(modele, donnees, new OptionsComposition(PourImprimante: pourImprimante));
        return RenduModele.Document(pages, CheminImage, pourImprimante ? calibration : null);
    }

    private async Task ImprimerAsync(int documentId, string? mode)
    {
        try
        {
            var detail = await _ventes.LireAsync(documentId);
            if (detail is null) return;
            var contexte = await ContexteAsync();
            mode ??= contexte.Modele.ApresVente;
            if (mode == "Rien") return;
            var titre = $"{detail.TypeLibelle} {detail.Numero}";

            if (TypeModeleDe(detail.Type) is not { } type)
            {
                ImprimerTicket(detail, contexte, titre, mode);
                return;
            }

            var donnees = DonneesImpression.Depuis(detail, contexte.Societe);
            var calibration = (await _parametres.LireAsync<CalibrationImpression>(ClesParametres.CalibrationImpression)).Pour(contexte.Modele.ImprimanteA4);
            var choix = await ChoixAsync(type, detail.ModeleVersionId);
            if (mode == "Direct")
            {
                var modele = choix[0].Modele;
                if (RenduModele.Imprimer(Construire(modele.Contenu, donnees, true, calibration), titre, contexte.Modele.ImprimanteA4, demander: false))
                    await _ventes.NoterImpressionAsync(documentId, modele.VersionId);
                return;
            }
            ApercuA4.Afficher(titre, choix, 0, (c, imprimante) => Construire(c.Modele.Contenu, donnees, imprimante, calibration), contexte.Modele.ImprimanteA4,
                c => _ = _ventes.NoterImpressionAsync(documentId, c.Modele.VersionId),
                donnees.Duplicata ? "Réimpression : DUPLICATA" : null);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }

    private void ImprimerTicket(DocumentDetail detail, ContexteImpression contexte, string titre, string mode)
    {
        var document = ImpressionDocuments.Document(detail, contexte, duplicata: detail.NombreImpressions > 0);
        var page = ImpressionDocuments.TaillePage(document);
        if (mode == "Direct")
        {
            if (ImpressionDocuments.Imprimer(document, titre, page, contexte.Modele.ImprimanteTicket, demander: false))
                _ = _ventes.NoterImpressionAsync(detail.Id);
            return;
        }
        ImpressionDocuments.Apercu(document, titre, page, contexte.Modele.ImprimanteTicket, () => _ = _ventes.NoterImpressionAsync(detail.Id));
    }

    /// <summary>
    /// Modèles proposés : d'abord celui gardé par le document (réimpression à l'identique), puis le modèle par défaut
    /// et les autres modèles du type (« réimprimer avec le modèle actuel »).
    /// </summary>
    private async Task<List<ChoixApercu>> ChoixAsync(TypeModele type, int? versionGardee)
    {
        var choix = new List<ChoixApercu>();
        if (versionGardee is { } v)
        {
            var origine = await _modeles.PourImpressionAsync(type, v);
            if (origine.VersionId == v) choix.Add(new ChoixApercu($"Modèle de la première impression — {origine.Nom}", origine));
        }
        foreach (var m in await _modeles.ListerAsync(type))
        {
            var modele = await _modeles.PourImpressionAsync(type, modeleId: m.Id);
            if (choix.Count > 0 && modele.VersionId == choix[0].Modele.VersionId) continue;
            choix.Add(new ChoixApercu((choix.Count > 0 && m.ParDefaut ? "Modèle actuel — " : "") + m.Nom + (m.ParDefaut ? " (par défaut)" : ""), modele));
        }
        return choix;
    }

    private async Task ReleveAsync(Releve releve)
    {
        try
        {
            var contexte = await ContexteAsync();
            var donnees = DonneesImpression.Depuis(releve, contexte.Societe, _horloge.GetUtcNow().UtcDateTime);
            var calibration = (await _parametres.LireAsync<CalibrationImpression>(ClesParametres.CalibrationImpression)).Pour(contexte.Modele.ImprimanteA4);
            var choix = await ChoixAsync(TypeModele.Releve, null);
            ApercuA4.Afficher($"Relevé — {releve.ClientNom}", choix, 0, (c, imprimante) => Construire(c.Modele.Contenu, donnees, imprimante, calibration),
                contexte.Modele.ImprimanteA4);
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }
}
