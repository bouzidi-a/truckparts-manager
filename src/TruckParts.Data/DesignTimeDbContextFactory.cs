using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TruckParts.Data;

/// <summary>Utilisé uniquement par l'outil « dotnet ef » pour générer les migrations.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TruckPartsDbContext>
{
    public TruckPartsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TruckPartsDbContext>()
            .UseSqlite("Data Source=conception.db")
            .Options;
        return new TruckPartsDbContext(options);
    }
}
