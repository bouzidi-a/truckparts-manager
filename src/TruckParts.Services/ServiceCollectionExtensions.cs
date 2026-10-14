using Microsoft.Extensions.DependencyInjection;
using TruckParts.Services.Securite;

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
        return services;
    }
}
