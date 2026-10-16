using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TruckParts.Data;

public static class ServiceCollectionExtensions
{
    /// <param name="config">Base locale ou serveur ; par défaut, celle de connexion.json.</param>
    public static IServiceCollection AddTruckPartsData(this IServiceCollection services, AppPaths chemins, ConfigurationBase? config = null)
    {
        var configuration = config ?? ConnexionBase.Lire(chemins);
        services.AddSingleton(chemins);
        services.AddSingleton(configuration);
        services.AddDbContextFactory<TruckPartsDbContext>(o => ConnexionBase.Configurer(o, chemins, configuration));
        return services;
    }
}
