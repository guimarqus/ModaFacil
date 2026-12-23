using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Sales;

namespace ModaFacil.Tests.Sales;

public class ReservationServiceTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Accepting_offer_reserves_stock_creates_sale_and_sets_end_of_day_utc()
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
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Verde", 3, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 2, 125m, CancellationToken.None);

        var accepted = await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);

        Assert.Equal(OfferStatus.Accepted, accepted.Status);
        var refreshedVariant = await db.ProductVariants.FindAsync(variant.Id);
        Assert.Equal(2, refreshedVariant!.ReservedQuantity);
        Assert.Equal(1, refreshedVariant.AvailableQuantity);

        var sale = Assert.Single(db.Sales);
        Assert.Equal(offer.Id, sale.OfferId);
        Assert.Equal(250m, sale.TotalAmount);
        Assert.Equal(SaleStatus.ReservedAwaitingOrderDetails, sale.Status);
        Assert.False(string.IsNullOrWhiteSpace(sale.OrderNumber));

        var reservation = Assert.Single(db.Reservations);
        Assert.Equal(sale.Id, reservation.SaleId);
        Assert.Equal(2, reservation.Quantity);
        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.True(reservation.ExpiresAtUtc > factory.Clock.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task Accepting_offer_fails_when_stock_is_insufficient()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Blusas", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Blusa", "Desc", "Zara", category.Id, ProductCondition.Excelente, 90m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "P", "Branco", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 2, 80m, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None));

        Assert.Equal(OfferStatus.Pending, (await db.Offers.FindAsync(offer.Id))!.Status);
        Assert.Equal(0, (await db.ProductVariants.FindAsync(variant.Id))!.ReservedQuantity);
        Assert.Empty(db.Sales);
        Assert.Empty(db.Reservations);
    }

    [Fact]
    public async Task Concurrent_accepts_for_last_unit_allow_only_one_reservation()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        Guid offer1Id, offer2Id, variantId;

        using (var scope = factory.Services.CreateScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
            var offers = scope.ServiceProvider.GetRequiredService<OfferService>();

            var category = await catalog.CreateCategoryAsync("Saias", CancellationToken.None);
            var product = await catalog.CreateProductAsync(new CreateProductRequest(
                "Saia", "Desc", "Renner", category.Id, ProductCondition.Excelente, 100m, "admin-1"), CancellationToken.None);
            var variant = await catalog.AddVariantAsync(product.Id, "M", "Preto", 1, CancellationToken.None);
            variantId = variant.Id;
            await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
            await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

            var conv1 = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
            var conv2 = await conversations.GetOrCreateAsync(product.Id, "cust-2", CancellationToken.None);
            offer1Id = (await offers.CreateOfferAsync(conv1.Id, "cust-1", variant.Id, 1, 90m, CancellationToken.None)).Id;
            offer2Id = (await offers.CreateOfferAsync(conv2.Id, "cust-2", variant.Id, 1, 95m, CancellationToken.None)).Id;
        }

        async Task<bool> TryAcceptAsync(Guid offerId)
        {
            using var s = factory.Services.CreateScope();
            var svc = s.ServiceProvider.GetRequiredService<OfferService>();
            try
            {
                await svc.AcceptOfferAsync(offerId, "admin-1", CancellationToken.None);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(TryAcceptAsync(offer1Id), TryAcceptAsync(offer2Id));
        Assert.Equal(1, results.Count(x => x));

        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<ModaFacilDbContext>();
        Assert.Equal(1, (await db.ProductVariants.FindAsync(variantId))!.ReservedQuantity);
        Assert.Single(db.Reservations);
    }

    [Fact]
    public async Task Expired_reservation_stays_reserved_until_admin_releases_or_customer_cancels()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var reservations = scope.ServiceProvider.GetRequiredService<ReservationService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Casacos", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Casaco", "Desc", "Zara", category.Id, ProductCondition.Bom, 200m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "G", "Bege", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 180m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);

        var reservation = Assert.Single(db.Reservations);
        factory.Clock.Advance(TimeSpan.FromDays(2));

        // Still reserved, just flagged as awaiting manual release
        Assert.True(reservation.IsAwaitingManualRelease(factory.Clock.GetUtcNow().UtcDateTime));
        Assert.Equal(1, (await db.ProductVariants.FindAsync(variant.Id))!.ReservedQuantity);

        await reservations.ReleaseByAdminAsync(reservation.Id, "admin-1", "Reserva vencida sem retorno", CancellationToken.None);

        Assert.Equal(ReservationStatus.ReleasedByAdmin, (await db.Reservations.FindAsync(reservation.Id))!.Status);
        Assert.Equal(0, (await db.ProductVariants.FindAsync(variant.Id))!.ReservedQuantity);
        Assert.Equal(SaleStatus.Cancelled, (await db.Sales.FindAsync(reservation.SaleId))!.Status);
    }

    [Fact]
    public async Task Customer_cancels_accepted_reservation_before_payment_and_frees_stock()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var reservations = scope.ServiceProvider.GetRequiredService<ReservationService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Calças", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Calça", "Desc", "Farm", category.Id, ProductCondition.Excelente, 130m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "38", "Azul", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 110m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);

        var reservation = Assert.Single(db.Reservations);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => reservations.CancelByCustomerBeforePaymentAsync(reservation.Id, "cust-2", CancellationToken.None));

        await reservations.CancelByCustomerBeforePaymentAsync(reservation.Id, "cust-1", CancellationToken.None);

        Assert.Equal(ReservationStatus.ReleasedByCustomerCancellation, (await db.Reservations.FindAsync(reservation.Id))!.Status);
        Assert.Equal(0, (await db.ProductVariants.FindAsync(variant.Id))!.ReservedQuantity);
        Assert.Equal(SaleStatus.Cancelled, (await db.Sales.FindAsync(reservation.SaleId))!.Status);
    }

    [Fact]
    public void End_of_day_uses_configured_timezone()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("America/Porto_Velho"); // UTC-4
        var utcNow = new DateTime(2026, 12, 23, 15, 0, 0, DateTimeKind.Utc); // 11:00 local

        var expiresUtc = StoreOptions.CalculateEndOfDayUtc(utcNow, tz);

        // 23:59:59 local = 03:59:59 UTC next day
        Assert.Equal(new DateTime(2026, 12, 24, 3, 59, 59, DateTimeKind.Utc), expiresUtc);
    }

    [Fact]
    public async Task Price_change_is_allowed_after_accepted_reservation_is_cancelled()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var reservations = scope.ServiceProvider.GetRequiredService<ReservationService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Vestidos", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Vestido", "Desc", "Farm", category.Id, ProductCondition.Excelente, 150m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Verde", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 130m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);

        // While reservation is active, price change must fail
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.UpdateProductAsync(
            product.Id,
            new UpdateProductRequest("Vestido", "Desc", "Farm", category.Id, ProductCondition.Excelente, 160m),
            CancellationToken.None));

        var reservation = Assert.Single(db.Reservations);
        await reservations.CancelByCustomerBeforePaymentAsync(reservation.Id, "cust-1", CancellationToken.None);

        // After negotiation is cancelled, price change must succeed
        await catalog.UpdateProductAsync(
            product.Id,
            new UpdateProductRequest("Vestido", "Desc", "Farm", category.Id, ProductCondition.Excelente, 160m),
            CancellationToken.None);
        Assert.Equal(160m, (await db.Products.FindAsync(product.Id))!.UnitPrice);
    }

    [Fact]
    public async Task Release_by_admin_rejects_reason_longer_than_300_chars()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var reservations = scope.ServiceProvider.GetRequiredService<ReservationService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Saias", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Saia", "Desc", "Zara", category.Id, ProductCondition.Bom, 90m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "P", "Preto", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 80m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);

        var reservation = Assert.Single(db.Reservations);
        await Assert.ThrowsAsync<ArgumentException>(
            () => reservations.ReleaseByAdminAsync(reservation.Id, "admin-1", new string('x', 301), CancellationToken.None));
    }
}
