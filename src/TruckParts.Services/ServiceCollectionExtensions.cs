using Microsoft.Extensions.DependencyInjection;
using TruckParts.Services.Achats;
using TruckParts.Services.Catalogue;
using TruckParts.Services.Etiquettes;
using TruckParts.Services.Rapports;
using TruckParts.Services.Impression;
using TruckParts.Services.Securite;
using TruckParts.Services.Stock;
using TruckParts.Services.Tiers;
using TruckParts.Services.Ventes;

namespace TruckParts.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTruckPartsServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new PasswordHasher());
        services.AddSingleton<SessionUtilisateur>();
        services.AddSingleton<AuditService>();
        services.AddSingleton<AuthService>();
        services.AddSingleton<UtilisateurService>();
        services.AddSingleton<ParametresService>();
        services.AddSingleton<SauvegardeService>();
        services.AddSingleton<NumerotationService>();
        services.AddSingleton<ReferentielService>();
        services.AddSingleton<ArticleService>();
        services.AddSingleton<StockService>();
        services.AddSingleton<EmplacementService>();
        services.AddSingleton<ImportArticlesService>();
        services.AddSingleton<EtiquetteService>();
        services.AddSingleton<ClientService>();
        services.AddSingleton<FournisseurService>();
        services.AddSingleton<ImportTiersService>();
        services.AddSingleton<VenteService>();
        services.AddSingleton<ReglementService>();
        services.AddSingleton<CaisseService>();
        services.AddSingleton<ModeleService>();
        services.AddSingleton<AchatService>();
        services.AddSingleton<ReglementFournisseurService>();
        services.AddSingleton<RapportService>();
        services.AddSingleton<InventaireService>();
        services.AddSingleton<RangementService>();
        services.AddSingleton<GarantieService>();
        services.AddSingleton<RelanceService>();
        services.AddSingleton<TransfertService>();
        services.AddSingleton<ReseauService>();
        services.AddSingleton<ImagesService>();
        services.AddSingleton<CopieExterneService>();
        services.AddSingleton<NettoyageService>();
        services.AddSingleton<MiseEnServiceService>();
        services.AddSingleton<TruckParts.Services.Achats.TarifsFournisseursService>();
        return services;
    }
}
