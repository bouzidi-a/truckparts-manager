using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TruckParts.Data.Postgres;

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations PostgreSQL (aucune connexion ouverte).</summary>
public sealed class ConceptionPostgres : IDesignTimeDbContextFactory<TruckPartsDbContext>
{
    public TruckPartsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TruckPartsDbContext>();
        ConnexionBase.ConfigurerPostgres(options, "Host=localhost;Database=conception;Username=conception");
        return new TruckPartsDbContext(options.Options);
    }
}
