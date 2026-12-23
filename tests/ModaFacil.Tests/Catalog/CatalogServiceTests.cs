using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Catalog;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Tests.Catalog;

public class CatalogServiceTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Category_slug_is_normalized_and_duplicate_is_rejected()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();

        var created = await catalog.CreateCategoryAsync("Calças & Jeans", CancellationToken.None);
        Assert.Equal("calcas-jeans", created.Slug);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.CreateCategoryAsync("Calcas Jeans", CancellationToken.None));
    }

    [Fact]
    public async Task Draft_product_is_hidden_from_public_catalog_until_published_with_photo_and_variant()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();

        var category = await catalog.CreateCategoryAsync("Vestidos", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            Title: "Vestido Floral",
            Description: "Vestido leve em algodão.",
            BrandName: "Farm",
            CategoryId: category.Id,
            Condition: ProductCondition.Excelente,
            UnitPrice: 129.90m,
            CreatedByUserId: "admin-1"), CancellationToken.None);

        Assert.Equal(ProductStatus.Draft, product.Status);
        Assert.Empty(await catalog.SearchPublicProductsAsync(new CatalogFilter(), CancellationToken.None));
        Assert.Null(await catalog.GetPublicProductAsync(product.Id, CancellationToken.None));

        // Cannot publish without variant and photo
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None));

        await catalog.AddVariantAsync(product.Id, "M", "Azul", 2, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None));

        using var ms = new MemoryStream(ValidPng);
        await catalog.UploadImageAsync(product.Id, "foto.png", "image/png", ms, CancellationToken.None);

        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var list = await catalog.SearchPublicProductsAsync(new CatalogFilter(), CancellationToken.None);
        Assert.Single(list);
        Assert.Equal("Vestido Floral", list[0].Title);
        Assert.Equal(129.90m, list[0].UnitPrice);

        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Hidden, CancellationToken.None);
        Assert.Empty(await catalog.SearchPublicProductsAsync(new CatalogFilter(), CancellationToken.None));
    }

    [Fact]
    public async Task Variant_uniqueness_is_normalized_and_stock_cannot_drop_below_reserved()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Blusas", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Blusa Seda", "Blusa macia", "Zara", category.Id, ProductCondition.NovoComEtiqueta, 89.00m, "admin-1"),
            CancellationToken.None);

        var variant = await catalog.AddVariantAsync(product.Id, " m ", " preto ", 3, CancellationToken.None);
        Assert.Equal("M", variant.Size);
        Assert.Equal("Preto", variant.Color);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.AddVariantAsync(product.Id, "M", "PRETO", 1, CancellationToken.None));

        variant.ReservedQuantity = 2;
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.UpdateVariantStockAsync(variant.Id, 1, CancellationToken.None));

        await catalog.UpdateVariantStockAsync(variant.Id, 2, CancellationToken.None);
        Assert.Equal(0, variant.AvailableQuantity);
    }

    [Fact]
    public async Task Public_search_filters_by_text_category_size_brand_and_price()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();

        var dresses = await catalog.CreateCategoryAsync("Vestidos", CancellationToken.None);
        var pants = await catalog.CreateCategoryAsync("Calças", CancellationToken.None);

        var p1 = await catalog.CreateProductAsync(new CreateProductRequest(
            "Vestido Linho", "Peça fresca", "Farm", dresses.Id, ProductCondition.Excelente, 150m, "admin-1"),
            CancellationToken.None);
        await catalog.AddVariantAsync(p1.Id, "P", "Branco", 1, CancellationToken.None);
        await catalog.UploadImageAsync(p1.Id, "1.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(p1.Id, ProductStatus.Published, CancellationToken.None);

        var p2 = await catalog.CreateProductAsync(new CreateProductRequest(
            "Calça Alfaiataria", "Corte reto", "Zara", pants.Id, ProductCondition.Bom, 95m, "admin-1"),
            CancellationToken.None);
        await catalog.AddVariantAsync(p2.Id, "M", "Preto", 2, CancellationToken.None);
        await catalog.UploadImageAsync(p2.Id, "2.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(p2.Id, ProductStatus.Published, CancellationToken.None);

        Assert.Single(await catalog.SearchPublicProductsAsync(new CatalogFilter(Query: "linho"), CancellationToken.None));
        Assert.Single(await catalog.SearchPublicProductsAsync(new CatalogFilter(CategoryId: pants.Id), CancellationToken.None));
        Assert.Single(await catalog.SearchPublicProductsAsync(new CatalogFilter(Size: "m"), CancellationToken.None));
        Assert.Single(await catalog.SearchPublicProductsAsync(new CatalogFilter(Brand: "farm"), CancellationToken.None));
        Assert.Single(await catalog.SearchPublicProductsAsync(new CatalogFilter(MinPrice: 100m, MaxPrice: 200m), CancellationToken.None));
        Assert.Empty(await catalog.SearchPublicProductsAsync(new CatalogFilter(MinPrice: 200m), CancellationToken.None));
    }

    [Fact]
    public async Task Upload_enforces_eight_image_limit_and_reorders_and_deletes()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();

        var category = await catalog.CreateCategoryAsync("Saias", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Saia Midi", "Saia plissada", "Renner", category.Id, ProductCondition.Excelente, 70m, "admin-1"),
            CancellationToken.None);

        for (var i = 0; i < 8; i++)
            await catalog.UploadImageAsync(product.Id, $"f{i}.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.UploadImageAsync(product.Id, "f9.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None));

        var loaded = await catalog.GetProductForAdminAsync(product.Id, CancellationToken.None);
        Assert.Equal(8, loaded!.Images.Count);
        var first = loaded.Images[0];
        var second = loaded.Images[1];

        await catalog.MoveImageAsync(product.Id, second.Id, -1, CancellationToken.None);
        var afterMove = await catalog.GetProductForAdminAsync(product.Id, CancellationToken.None);
        Assert.Equal(second.Id, afterMove!.Images[0].Id);
        Assert.Equal(first.Id, afterMove.Images[1].Id);

        await catalog.DeleteImageAsync(product.Id, second.Id, CancellationToken.None);
        var afterDelete = await catalog.GetProductForAdminAsync(product.Id, CancellationToken.None);
        Assert.Equal(7, afterDelete!.Images.Count);
        Assert.Equal(Enumerable.Range(0, 7), afterDelete.Images.Select(x => x.SortOrder));
        Assert.Equal(7, factory.Images.Objects.Count);
    }

    [Fact]
    public async Task Negative_price_and_negative_stock_are_rejected()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var category = await catalog.CreateCategoryAsync("Casacos", CancellationToken.None);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => catalog.CreateProductAsync(
            new CreateProductRequest("Casaco", "Desc", "Marca", category.Id, ProductCondition.Bom, -1m, "admin-1"),
            CancellationToken.None));

        var p = await catalog.CreateProductAsync(
            new CreateProductRequest("Casaco", "Desc", "Marca", category.Id, ProductCondition.Bom, 100m, "admin-1"),
            CancellationToken.None);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => catalog.AddVariantAsync(p.Id, "G", "Bege", -1, CancellationToken.None));
    }
}
