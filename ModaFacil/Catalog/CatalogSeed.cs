using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Catalog;

public static class CatalogSeed
{
    private static readonly string[] DefaultCategories =
    [
        "Vestidos",
        "Blusas",
        "Calças",
        "Saias",
        "Casacos",
        "Conjuntos",
        "Acessórios"
    ];

    public static async Task SeedCategoriesAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();
        if (await db.Categories.AnyAsync(cancellationToken))
            return;

        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        foreach (var name in DefaultCategories)
        {
            db.Categories.Add(new Category
            {
                Name = name,
                Slug = CatalogService.ToSlug(name),
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
