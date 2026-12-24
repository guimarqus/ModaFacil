using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ModaFacil.Infrastructure.Persistence;

public sealed class ModaFacilDesignTimeDbContextFactory : IDesignTimeDbContextFactory<ModaFacilDbContext>
{
    public ModaFacilDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__ModaFacil");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Defina ConnectionStrings__ModaFacil para executar ferramentas EF Core.");

        var options = new DbContextOptionsBuilder<ModaFacilDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new ModaFacilDbContext(options);
    }
}
