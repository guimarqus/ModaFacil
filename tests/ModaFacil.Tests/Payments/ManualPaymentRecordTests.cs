using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Payments;
using ModaFacil.Pages.Conversations;
using ModaFacil.Sales;

namespace ModaFacil.Tests.Payments;

public class ManualPaymentRecordTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Payment_page_accepts_decimal_amount_with_html_number_separator()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var catalog = services.GetRequiredService<CatalogService>();
        var conversations = services.GetRequiredService<ConversationService>();
        var offers = services.GetRequiredService<OfferService>();
        var reservations = services.GetRequiredService<ReservationService>();
        var payments = services.GetRequiredService<PaymentService>();
        var users = services.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ModaFacil.Accounts.ApplicationUser>>();
        var db = services.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Blusas", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Blusa", "Desc", "Zara", category.Id, ProductCondition.Excelente, 100m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Preto", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);
        var conversation = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conversation.Id, "cust-1", variant.Id, 1, 90.50m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);
        var sale = Assert.Single(db.Sales);
        await reservations.ConfirmOrderAsync(sale.Id, "cust-1", "Loja", CancellationToken.None);

        var page = new DetailsModel(conversations, offers, reservations, payments,
            services.GetRequiredService<SaleCompletionService>(), services.GetRequiredService<SaleAftercareService>(), users, factory.Clock)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = services }
            }
        };
        page.PageContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "admin-1"), new Claim(ClaimTypes.Role, ModaFacil.Accounts.AccountRoles.Admin)], "test"));

        var result = await page.OnPostRecordPaymentAsync(conversation.Id, sale.Id, "90.50",
            PaymentChannel.Presencial, "Pagamento sintético", "E2E-NO-MONEY", CancellationToken.None);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal(PaymentRecordStatus.Confirmed, Assert.Single(db.PaymentRecords).Status);
    }

    [Fact]
    public async Task Admin_records_external_payment_once_and_can_record_refund()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var reservations = scope.ServiceProvider.GetRequiredService<ReservationService>();
        var payments = scope.ServiceProvider.GetRequiredService<PaymentService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Blusas", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Blusa", "Desc", "Zara", category.Id, ProductCondition.Excelente, 100m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Preto", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conv.Id, "cust-1", variant.Id, 1, 90m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);
        var sale = Assert.Single(db.Sales);
        await reservations.ConfirmOrderAsync(sale.Id, "cust-1", "Loja", CancellationToken.None);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => payments.RecordExternalPaymentAsync(
            sale.Id, "admin-1", 0m, PaymentChannel.WhatsApp, "Pix", "ref-0", CancellationToken.None));

        await Assert.ThrowsAsync<InvalidOperationException>(() => payments.RecordExternalPaymentAsync(
            sale.Id, "admin-1", 50m, PaymentChannel.WhatsApp, "Pix", "ref-parcial", CancellationToken.None));

        var record = await payments.RecordExternalPaymentAsync(
            sale.Id, "admin-1", 90m, PaymentChannel.WhatsApp, "Pix", "COMPROVANTE-123", CancellationToken.None);

        Assert.Equal(PaymentRecordStatus.Confirmed, record.Status);
        Assert.Equal(SaleStatus.PaidAwaitingMeeting, (await db.Sales.FindAsync(sale.Id))!.Status);

        // Duplicate confirmed payment must fail
        await Assert.ThrowsAsync<InvalidOperationException>(() => payments.RecordExternalPaymentAsync(
            sale.Id, "admin-1", 90m, PaymentChannel.Presencial, "Dinheiro", null, CancellationToken.None));

        var refunded = await payments.RecordExternalRefundAsync(record.Id, "admin-1", "ESTORNO-456", CancellationToken.None);
        Assert.Equal(PaymentRecordStatus.RefundRecorded, refunded.Status);
        Assert.Equal("ESTORNO-456", refunded.RefundReference);
        Assert.NotNull(refunded.RefundRecordedAtUtc);
    }

    [Fact]
    public async Task Payment_is_rejected_until_customer_confirms_order()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var offers = scope.ServiceProvider.GetRequiredService<OfferService>();
        var payments = scope.ServiceProvider.GetRequiredService<PaymentService>();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();

        var category = await catalog.CreateCategoryAsync("Saias", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Saia", "Desc", "Farm", category.Id, ProductCondition.Excelente, 100m, "admin-1"), CancellationToken.None);
        var variant = await catalog.AddVariantAsync(product.Id, "M", "Azul", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);
        var conversation = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var offer = await offers.CreateOfferAsync(conversation.Id, "cust-1", variant.Id, 1, 100m, CancellationToken.None);
        await offers.AcceptOfferAsync(offer.Id, "admin-1", CancellationToken.None);
        var sale = Assert.Single(db.Sales);

        await Assert.ThrowsAsync<InvalidOperationException>(() => payments.RecordExternalPaymentAsync(
            sale.Id, "admin-1", 100m, PaymentChannel.Presencial, "Pix", null, CancellationToken.None));

        Assert.Empty(db.PaymentRecords);
        Assert.Equal(SaleStatus.ReservedAwaitingOrderDetails, sale.Status);
    }
}
