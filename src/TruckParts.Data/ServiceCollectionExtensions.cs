using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TruckParts.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTruckPartsData(this IServiceCollection services, AppPaths chemins)
    {
        services.AddSingleton(chemins);
        services.AddDbContextFactory<TruckPartsDbContext>(o => o.UseSqlite(chemins.ChaineConnexion));
        return services;
    }
}
