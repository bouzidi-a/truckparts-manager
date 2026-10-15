using CommunityToolkit.Mvvm.Messaging;
using TruckParts.App.ViewModels;
using TruckParts.Domain.Parametres;
using TruckParts.Services;
using TruckParts.Services.Ventes;

namespace TruckParts.App.Infrastructure;

/// <summary>
/// Imprime les documents à la demande (bouton Imprimer) et après chaque vente au comptoir selon le réglage
/// « Après une vente » : aperçu, impression directe sur l'imprimante choisie, ou rien. Compte les impressions (DUPLICATA).
/// </summary>
public sealed class ServiceImpression : IRecipient<ImprimerDocumentMessage>, IRecipient<DocumentValideMessage>
{
    private readonly VenteService _ventes;
    private readonly ParametresService _parametres;

    public ServiceImpression(VenteService ventes, ParametresService parametres)
    {
        _ventes = ventes;
        _parametres = parametres;
        ImpressionDocuments.Contexte = ContexteAsync;
        WeakReferenceMessenger.Default.Register<ImprimerDocumentMessage>(this);
        WeakReferenceMessenger.Default.Register<DocumentValideMessage>(this);
    }

    public async Task<ContexteImpression> ContexteAsync()
    {
        var societe = await _parametres.LireAsync<SocieteInfo>(ClesParametres.Societe);
        var modele = await _parametres.LireAsync<ModelesImpression>(ClesParametres.ModelesImpression);
        return new ContexteImpression(societe, _parametres.CheminImage(societe.LogoFichier), modele);
    }

    public void Receive(ImprimerDocumentMessage message) => _ = ImprimerAsync(message.DocumentId, "Apercu");

    public void Receive(DocumentValideMessage message)
    {
        if (message.DepuisComptoir) _ = ImprimerAsync(message.DocumentId, null);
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

            var document = ImpressionDocuments.Document(detail, contexte, duplicata: detail.NombreImpressions > 0);
            var page = ImpressionDocuments.TaillePage(document);
            var imprimante = ImpressionDocuments.EstTicket(detail.Type) ? contexte.Modele.ImprimanteTicket : contexte.Modele.ImprimanteA4;
            var titre = $"{detail.TypeLibelle} {detail.Numero}";
            if (mode == "Direct")
            {
                if (ImpressionDocuments.Imprimer(document, titre, page, imprimante, demander: false))
                    await _ventes.NoterImpressionAsync(documentId);
                return;
            }
            ImpressionDocuments.Apercu(document, titre, page, imprimante, () => _ = _ventes.NoterImpressionAsync(documentId));
        }
        catch (Exception ex)
        {
            JournalErreurs.Ecrire(ex);
            Dialogues.Erreur($"Impression impossible : {ex.Message}");
        }
    }
}
