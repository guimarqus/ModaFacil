using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Sales;

namespace ModaFacil.Tests.Sales;

public class WhatsAppOrderLinkTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public void Builds_exact_url_encoded_whatsapp_draft_without_date()
    {
        var url = WhatsAppOrderLinkBuilder.Build(
            "5569992117425",
            "MF-20261223-ABC123",
            "Vestido Floral & Linho",
            125.50m,
            "M / Verde Água",
            2,
            "Centro - Loja ModaFácil");

        Assert.StartsWith("https://wa.me/5569992117425?text=", url);
        var decoded = Uri.UnescapeDataString(url.Split("?text=")[1]);
        Assert.Equal(
            "Quero realizar a compra do pedido MF-20261223-ABC123, produto Vestido Floral & Linho, pelo valor de R$ 251,00, tamanho/cor M / Verde Água, quantidade 2, para o local Centro - Loja ModaFácil.",
            decoded);
    }

    [Fact]
    public async Task Customer_confirms_order_and_gets_whatsapp_link_without_marking_paid()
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
            "Vestido Azul", "Leve", "Farm", category.Id, ProductCondition.Excelente, 150m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Azul", 2, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 130m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);
        var sale = Assert.Single(db.Sales);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => reservations.ConfirmOrderAsync(sale.Id, "cust-2", "Loja", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => reservations.ConfirmOrderAsync(sale.Id, "cust-1", "   ", CancellationToken.None));

        var result = await reservations.ConfirmOrderAsync(sale.Id, "cust-1", "Loja Centro", CancellationToken.None);

        Assert.StartsWith("https://wa.me/5569992117425?text=", result.WhatsAppUrl);
        var updated = await db.Sales.FindAsync(sale.Id);
        Assert.Equal(SaleStatus.OrderConfirmedWhatsAppReady, updated!.Status);
        Assert.Equal("Loja Centro", updated.MeetingLocation);
        Assert.NotNull(updated.OrderConfirmedAtUtc);
    }
}
