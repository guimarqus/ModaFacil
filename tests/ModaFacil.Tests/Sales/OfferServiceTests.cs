using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Sales;

namespace ModaFacil.Tests.Sales;

public class OfferServiceTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Pending_offer_does_not_reserve_stock_and_blocks_product_price_change()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Vestidos", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Vestido", "Desc", "Farm", category.Id, ProductCondition.Excelente, 150m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Verde", 2, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 120m, CancellationToken.None);

        Assert.Equal(OfferStatus.Pending, offer.Status);
        var refreshedVariant = await db.ProductVariants.FindAsync(variant.Id);
        Assert.Equal(0, refreshedVariant!.ReservedQuantity);

        // Changing price while offer is Pending must fail
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.UpdateProductAsync(
            product.Id,
            new UpdateProductRequest("Vestido", "Desc", "Farm", category.Id, ProductCondition.Excelente, 160m),
            CancellationToken.None));

        // Rejecting offer unlocks price change
        await offers.RejectOfferAsync(offer.Id, "admin-1", CancellationToken.None);
        await catalog.UpdateProductAsync(
            product.Id,
            new UpdateProductRequest("Vestido", "Desc", "Farm", category.Id, ProductCondition.Excelente, 160m),
            CancellationToken.None);
    }

    [Fact]
    public async Task Admin_accept_snapshots_price_and_rejects_invalid_transitions()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();

        var category = await catalog.CreateCategoryAsync("Calças", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Calça", "Desc", "Zara", category.Id, ProductCondition.Bom, 100m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "38", "Preto", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 85m, CancellationToken.None);

        var accepted = await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);
        Assert.Equal(OfferStatus.Accepted, accepted.Status);
        Assert.Equal(85m, accepted.AcceptedUnitPrice);
        Assert.Equal("admin-1", accepted.DecidedByAdminId);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => offers.RejectOfferAsync(offer.Id, "admin-1", CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None));
    }

    [Fact]
    public async Task Other_customer_cannot_create_or_cancel_offer_in_foreign_conversation()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();

        var category = await catalog.CreateCategoryAsync("Casacos", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Casaco", "Desc", "Renner", category.Id, ProductCondition.Excelente, 200m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "G", "Bege", 2, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => offers.CreateOfferAsync(conv.Id, "cust-2", variant.Id, 1, 180m, CancellationToken.None));

        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 180m, CancellationToken.None);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => offers.CancelOfferByCustomerAsync(offer.Id, "cust-2", CancellationToken.None));

        var cancelled = await offers.CancelOfferByCustomerAsync(offer.Id, "cust-1", CancellationToken.None);
        Assert.Equal(OfferStatus.CancelledByCustomer, cancelled.Status);
    }
}
