using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Payments;
using ModaFacil.Sales;

namespace ModaFacil.Tests.Sales;

public sealed class CompletionAndAftercareTests
{
    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Admin_completion_consumes_physical_and_reserved_stock_once()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();
        var (sale, variant) = await CreatePaidSaleAsync(scope.ServiceProvider, 3, 2);
        var completion = scope.ServiceProvider.GetRequiredService<SaleCompletionService>();
        await completion.SetMeetingLocationAsync(sale.Id, "admin-1", "Loja", CancellationToken.None);

        await completion.CompleteAsync(sale.Id, "admin-1", CancellationToken.None);
        await completion.CompleteAsync(sale.Id, "admin-1", CancellationToken.None);

        var savedSale = await db.Sales.FindAsync(sale.Id);
        var savedVariant = await db.ProductVariants.FindAsync(variant.Id);
        Assert.Equal(SaleStatus.Completed, savedSale!.Status);
        Assert.Equal("admin-1", savedSale.CompletedByAdminId);
        Assert.Equal(1, savedVariant!.OnHandQuantity);
        Assert.Equal(0, savedVariant.ReservedQuantity);
        Assert.Equal(ReservationStatus.ConvertedToCompletedSale, (await db.Reservations.SingleAsync()).Status);
        Assert.Single(db.SaleEvents.Where(x => x.Type == "SaleCompleted"));
    }

    [Fact]
    public async Task Return_requires_external_refund_before_inspection_and_only_then_restocks()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ModaFacilDbContext>();
        var (sale, variant) = await CreatePaidSaleAsync(services, 1, 1);
        await services.GetRequiredService<SaleCompletionService>().SetMeetingLocationAsync(sale.Id, "admin-1", "Loja", CancellationToken.None);
        await services.GetRequiredService<SaleCompletionService>().CompleteAsync(sale.Id, "admin-1", CancellationToken.None);

        var aftercare = services.GetRequiredService<SaleAftercareService>();
        var request = await aftercare.RequestReturnAsync(sale.Id, "cust-1", "Não serviu", CancellationToken.None);
        await aftercare.DecideAsync(request.Id, "admin-1", true, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(() => aftercare.InspectReturnAsync(
            request.Id, "admin-1", ProductCondition.Bom, true, null, CancellationToken.None));
        Assert.Equal(0, (await db.ProductVariants.FindAsync(variant.Id))!.OnHandQuantity);

        await aftercare.RecordRefundAsync(request.Id, "admin-1", "REF-1", CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(() => aftercare.InspectReturnAsync(
            request.Id, "admin-1", ProductCondition.Excelente, true, "Peça recebida e conferida", CancellationToken.None));
        await aftercare.RecordReturnReceivedAsync(request.Id, "admin-1", CancellationToken.None);
        var inspected = await aftercare.InspectReturnAsync(
            request.Id, "admin-1", ProductCondition.Excelente, true, "Peça recebida e conferida", CancellationToken.None);
        var repeated = await aftercare.InspectReturnAsync(
            request.Id, "admin-1", ProductCondition.Excelente, true, "Peça recebida e conferida", CancellationToken.None);

        Assert.Equal(SaleRequestStatus.InspectedRestocked, inspected.Status);
        Assert.NotNull(inspected.ItemReceivedAtUtc);
        Assert.NotNull(inspected.InspectedAtUtc);
        Assert.Equal(inspected.Id, repeated.Id);
        Assert.Equal(1, (await db.ProductVariants.FindAsync(variant.Id))!.OnHandQuantity);
        Assert.Equal(PaymentRecordStatus.RefundRecorded, (await db.PaymentRecords.SingleAsync()).Status);
        Assert.Single(db.SaleEvents.Where(x => x.Type == "ReturnInspectedRestocked"));
    }

    [Fact]
    public async Task Paid_cancellation_releases_reservation_only_after_refund_is_recorded()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ModaFacilDbContext>();
        var (sale, variant) = await CreatePaidSaleAsync(services, 2, 1);
        var aftercare = services.GetRequiredService<SaleAftercareService>();
        var request = await aftercare.RequestCancellationAsync(sale.Id, "cust-1", "Não vou conseguir retirar", CancellationToken.None);
        await aftercare.DecideAsync(request.Id, "admin-1", true, CancellationToken.None);

        Assert.Equal(1, (await db.ProductVariants.FindAsync(variant.Id))!.ReservedQuantity);
        await aftercare.RecordRefundAsync(request.Id, "admin-1", "REF-CANCEL", CancellationToken.None);

        Assert.Equal(SaleRequestStatus.Cancelled, (await db.SaleAftercareRequests.FindAsync(request.Id))!.Status);
        Assert.Equal(SaleStatus.Cancelled, (await db.Sales.FindAsync(sale.Id))!.Status);
        Assert.Equal(0, (await db.ProductVariants.FindAsync(variant.Id))!.ReservedQuantity);
        Assert.Equal(2, (await db.ProductVariants.FindAsync(variant.Id))!.OnHandQuantity);
    }

    [Fact]
    public async Task Pending_paid_cancellation_blocks_sale_completion()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var (sale, _) = await CreatePaidSaleAsync(services, 1, 1);
        var completion = services.GetRequiredService<SaleCompletionService>();
        await completion.SetMeetingLocationAsync(sale.Id, "admin-1", "Loja", CancellationToken.None);
        var aftercare = services.GetRequiredService<SaleAftercareService>();
        await aftercare.RequestCancellationAsync(sale.Id, "cust-1", "Desisti", CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            completion.CompleteAsync(sale.Id, "admin-1", CancellationToken.None));
    }

    [Fact]
    public async Task Admin_cannot_release_paid_reservation_without_recording_refund()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ModaFacilDbContext>();
        var (sale, variant) = await CreatePaidSaleAsync(services, 1, 1);
        var reservation = await db.Reservations.SingleAsync(x => x.SaleId == sale.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => services.GetRequiredService<ReservationService>()
            .ReleaseByAdminAsync(reservation.Id, "admin-1", "Cancelamento", CancellationToken.None));

        Assert.Equal(SaleStatus.PaidAwaitingMeeting, (await db.Sales.FindAsync(sale.Id))!.Status);
        Assert.Equal(1, (await db.ProductVariants.FindAsync(variant.Id))!.ReservedQuantity);
    }

    private static async Task<(Sale Sale, ProductVariant Variant)> CreatePaidSaleAsync(
        IServiceProvider services, int stock, int quantity)
    {
        var catalog = services.GetRequiredService<CatalogService>();
        var conversations = services.GetRequiredService<ConversationService>();
        var offers = services.GetRequiredService<OfferService>();
        var reservations = services.GetRequiredService<ReservationService>();
        var payments = services.GetRequiredService<PaymentService>();
        var db = services.GetRequiredService<ModaFacilDbContext>();
        var category = await catalog.CreateCategoryAsync("Blusas", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Blusa", "Descrição", "Loja", category.Id, ProductCondition.Excelente, 40m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Azul", stock, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);
        var conversation = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conversation.Id, "cust-1", variant.Id, quantity, 40m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);
        var sale = await db.Sales.SingleAsync();
        await reservations.ConfirmOrderAsync(sale.Id, "cust-1", "Loja", CancellationToken.None);
        await payments.RecordExternalPaymentAsync(sale.Id, "admin-1", sale.TotalAmount, PaymentChannel.Presencial, null, null, CancellationToken.None);
        return (sale, variant);
    }
}
