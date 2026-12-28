using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Payments;
using ModaFacil.Sales;
using ModaFacil.Infrastructure.Storage;
using Npgsql;

namespace ModaFacil.Tests.Infrastructure;

public sealed class PostgresConcurrencyTests
{
    [PostgresIntegrationFact]
    public async Task Stale_order_confirmation_cannot_downgrade_paid_sale()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId;
        await using (var seed = database.CreateContext())
            saleId = (await SeedSaleAsync(seed, SaleStatus.AwaitingExternalPayment, reserved: true)).SaleId;

        await using var stale = database.CreateContext();
        await stale.Sales.Include(x => x.Reservation).SingleAsync(x => x.Id == saleId);
        await using (var paymentDb = database.CreateContext())
            await new PaymentService(paymentDb, TimeProvider.System).RecordExternalPaymentAsync(
                saleId, "admin", 80m, PaymentChannel.Presencial, null, null, CancellationToken.None);

        var reservationService = new ReservationService(stale, TimeProvider.System, Options.Create(new StoreOptions()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => reservationService.ConfirmOrderAsync(
            saleId, "customer", "Loja", CancellationToken.None));

        await using var verify = database.CreateContext();
        Assert.Equal(SaleStatus.PaidAwaitingMeeting, (await verify.Sales.SingleAsync(x => x.Id == saleId)).Status);
        Assert.Single(await verify.PaymentRecords.Where(x => x.SaleId == saleId).ToListAsync());
    }

    [PostgresIntegrationFact]
    public async Task Stale_order_confirmation_cannot_reopen_cancelled_sale()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId;
        await using (var seed = database.CreateContext())
            saleId = (await SeedSaleAsync(seed, SaleStatus.ReservedAwaitingOrderDetails, reserved: true)).SaleId;

        await using var stale = database.CreateContext();
        await stale.Sales.Include(x => x.Reservation).SingleAsync(x => x.Id == saleId);
        await using (var releaseDb = database.CreateContext())
        {
            var reservationId = (await releaseDb.Reservations.SingleAsync(x => x.SaleId == saleId)).Id;
            await new ReservationService(releaseDb, TimeProvider.System, Options.Create(new StoreOptions()))
                .ReleaseByAdminAsync(reservationId, "admin", "Cancelado", CancellationToken.None);
        }

        var reservationService = new ReservationService(stale, TimeProvider.System, Options.Create(new StoreOptions()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => reservationService.ConfirmOrderAsync(
            saleId, "customer", "Loja", CancellationToken.None));

        await using var verify = database.CreateContext();
        Assert.Equal(SaleStatus.Cancelled, (await verify.Sales.SingleAsync(x => x.Id == saleId)).Status);
    }

    [PostgresIntegrationFact]
    public async Task Release_rejects_insufficient_reserved_stock_without_cancelling_sale()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId, variantId, reservationId;
        await using (var seed = database.CreateContext())
        {
            (saleId, variantId) = await SeedSaleAsync(seed, SaleStatus.ReservedAwaitingOrderDetails, reserved: true);
            reservationId = (await seed.Reservations.SingleAsync(x => x.SaleId == saleId)).Id;
            var variant = await seed.ProductVariants.SingleAsync(x => x.Id == variantId);
            variant.ReservedQuantity = 0;
            await seed.SaveChangesAsync();
        }

        await using (var db = database.CreateContext())
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                new ReservationService(db, TimeProvider.System, Options.Create(new StoreOptions()))
                    .ReleaseByAdminAsync(reservationId, "admin", "Tentativa", CancellationToken.None));

        await using var verify = database.CreateContext();
        Assert.Equal(SaleStatus.ReservedAwaitingOrderDetails, (await verify.Sales.SingleAsync(x => x.Id == saleId)).Status);
        Assert.Equal(ReservationStatus.Active, (await verify.Reservations.SingleAsync(x => x.Id == reservationId)).Status);
        Assert.Equal(0, (await verify.ProductVariants.SingleAsync(x => x.Id == variantId)).ReservedQuantity);
    }

    [PostgresIntegrationFact]
    public async Task Price_change_waits_for_offer_creation_and_preserves_offer_price_rule()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid productId, categoryId, variantId, conversationId;
        await using (var seed = database.CreateContext())
        {
            var now = DateTime.UtcNow;
            var category = new Category { Name = "Teste", Slug = "teste", CreatedAtUtc = now, UpdatedAtUtc = now };
            var product = new Product { Title = "Blusa", Description = "Teste", BrandName = "Loja", Category = category,
                Condition = ProductCondition.Bom, UnitPrice = 80m, CreatedByUserId = "admin", CreatedAtUtc = now, UpdatedAtUtc = now };
            var variant = new ProductVariant { Product = product, Size = "M", Color = "Azul", OnHandQuantity = 1 };
            var conversation = new Conversation { Product = product, CustomerId = "customer", Status = ConversationStatus.Open,
                CreatedAtUtc = now, LastMessageAtUtc = now };
            seed.AddRange(product, variant, conversation);
            await seed.SaveChangesAsync();
            (productId, categoryId, variantId, conversationId) = (product.Id, category.Id, variant.Id, conversation.Id);
        }

        await using var offerDb = database.CreateContext();
        await using var offerTransaction = await offerDb.Database.BeginTransactionAsync();
        await new OfferService(offerDb, TimeProvider.System, Options.Create(new StoreOptions()))
            .CreateOfferAsync(conversationId, "customer", variantId, 1, 75m, CancellationToken.None);

        await using var editDb = database.CreateContext();
        var edit = new CatalogService(editDb, new FakeProductImageStorage(), TimeProvider.System)
            .UpdateProductAsync(productId, new UpdateProductRequest("Blusa", "Teste", "Loja", categoryId, ProductCondition.Bom, 90m), CancellationToken.None);
        await Task.Delay(100);
        Assert.False(edit.IsCompleted);
        await offerTransaction.CommitAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => edit);

        await using var verify = database.CreateContext();
        Assert.Equal(80m, (await verify.Products.SingleAsync(x => x.Id == productId)).UnitPrice);
        Assert.Single(await verify.Offers.Where(x => x.ConversationId == conversationId).ToListAsync());
    }

    [PostgresIntegrationFact]
    public async Task Concurrent_offer_acceptance_cannot_reserve_the_last_unit_twice()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid variantId, firstOfferId, secondOfferId;
        await using (var db = database.CreateContext())
        {
            (variantId, firstOfferId, secondOfferId) = await SeedOffersAsync(db, 1);
        }

        async Task<bool> Accept(Guid offerId)
        {
            await using var db = database.CreateContext();
            try
            {
                await new OfferService(db, TimeProvider.System, Options.Create(new StoreOptions()))
                    .AcceptOfferAsync(offerId, "admin", CancellationToken.None);
                return true;
            }
            catch (InvalidOperationException) { return false; }
        }

        var results = await Task.WhenAll(Accept(firstOfferId), Accept(secondOfferId));
        await using var verify = database.CreateContext();
        Assert.Single(results, x => x);
        Assert.Equal(1, (await verify.ProductVariants.SingleAsync(x => x.Id == variantId)).ReservedQuantity);
        Assert.Single(await verify.Reservations.ToListAsync());
        Assert.Single(await verify.Sales.ToListAsync());
    }

    [PostgresIntegrationFact]
    public async Task Concurrent_payment_records_create_one_external_payment()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId;
        await using (var db = database.CreateContext())
            saleId = (await SeedSaleAsync(db, SaleStatus.OrderConfirmedWhatsAppReady, reserved: true)).SaleId;

        async Task<bool> Record()
        {
            await using var db = database.CreateContext();
            try
            {
                await new PaymentService(db, TimeProvider.System).RecordExternalPaymentAsync(
                    saleId, "admin", 80m, PaymentChannel.Presencial, null, null, CancellationToken.None);
                return true;
            }
            catch (InvalidOperationException) { return false; }
        }

        var results = await Task.WhenAll(Record(), Record());
        await using var verify = database.CreateContext();
        Assert.Single(results, x => x);
        Assert.Single(await verify.PaymentRecords.ToListAsync());
        Assert.Equal(SaleStatus.PaidAwaitingMeeting, (await verify.Sales.SingleAsync(x => x.Id == saleId)).Status);
    }

    [PostgresIntegrationFact]
    public async Task Concurrent_sale_completion_consumes_inventory_once()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId, variantId;
        await using (var db = database.CreateContext())
        {
            var seeded = await SeedSaleAsync(db, SaleStatus.PaidAwaitingMeeting, reserved: true);
            saleId = seeded.SaleId;
            variantId = seeded.VariantId;
            var sale = await db.Sales.SingleAsync(x => x.Id == saleId);
            sale.MeetingLocation = "Local combinado";
            await db.SaveChangesAsync();
        }

        async Task<bool> Complete()
        {
            await using var db = database.CreateContext();
            try
            {
                await new SaleCompletionService(db, TimeProvider.System).CompleteAsync(saleId, "admin", CancellationToken.None);
                return true;
            }
            catch (InvalidOperationException) { return false; }
        }

        var results = await Task.WhenAll(Complete(), Complete());
        await using var verify = database.CreateContext();
        Assert.All(results, Assert.True);
        Assert.Equal(0, (await verify.ProductVariants.SingleAsync(x => x.Id == variantId)).ReservedQuantity);
        Assert.Equal(0, (await verify.ProductVariants.SingleAsync(x => x.Id == variantId)).OnHandQuantity);
        Assert.Single(await verify.SaleEvents.Where(x => x.Type == "SaleCompleted").ToListAsync());
    }

    [PostgresIntegrationFact]
    public async Task Concurrent_admin_release_decrements_reserved_stock_once()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId, variantId;
        await using (var db = database.CreateContext())
        {
            var seeded = await SeedSaleAsync(db, SaleStatus.ReservedAwaitingOrderDetails, reserved: true);
            saleId = seeded.SaleId;
            variantId = seeded.VariantId;
        }
        Guid reservationId;
        await using (var db = database.CreateContext())
            reservationId = (await db.Reservations.SingleAsync(x => x.SaleId == saleId)).Id;

        async Task<bool> Release()
        {
            await using var db = database.CreateContext();
            try
            {
                await new ReservationService(db, TimeProvider.System, Options.Create(new StoreOptions()))
                    .ReleaseByAdminAsync(reservationId, "admin", "Reserva encerrada", CancellationToken.None);
                return true;
            }
            catch (Exception ex) when (ex is InvalidOperationException or PostgresException or DbUpdateException) { return false; }
        }

        var results = await Task.WhenAll(Release(), Release());
        await using var verify = database.CreateContext();
        Assert.Single(results, x => x);
        Assert.Equal(0, (await verify.ProductVariants.SingleAsync(x => x.Id == variantId)).ReservedQuantity);
        Assert.Equal(ReservationStatus.ReleasedByAdmin, (await verify.Reservations.SingleAsync(x => x.SaleId == saleId)).Status);
        Assert.Equal(SaleStatus.Cancelled, (await verify.Sales.SingleAsync(x => x.Id == saleId)).Status);
    }

    [PostgresIntegrationFact]
    public async Task Concurrent_cancellation_request_and_completion_cannot_leave_request_on_completed_sale()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId;
        await using (var db = database.CreateContext())
        {
            var seeded = await SeedSaleAsync(db, SaleStatus.PaidAwaitingMeeting, reserved: true);
            saleId = seeded.SaleId;
            var sale = await db.Sales.SingleAsync(x => x.Id == saleId);
            sale.MeetingLocation = "Local combinado";
            await db.SaveChangesAsync();
        }

        async Task<bool> Complete()
        {
            await using var db = database.CreateContext();
            try { await new SaleCompletionService(db, TimeProvider.System).CompleteAsync(saleId, "admin", CancellationToken.None); return true; }
            catch (InvalidOperationException) { return false; }
        }
        async Task<bool> Request()
        {
            await using var db = database.CreateContext();
            try { await CreateAftercare(db).RequestCancellationAsync(saleId, "customer", "Desistência", CancellationToken.None); return true; }
            catch (InvalidOperationException) { return false; }
        }

        await Task.WhenAll(Complete(), Request());
        await using var verify = database.CreateContext();
        var saleAfterRace = await verify.Sales.SingleAsync(x => x.Id == saleId);
        var activeRequests = await verify.SaleAftercareRequests.CountAsync(x => x.SaleId == saleId && x.Status == SaleRequestStatus.Pending);
        Assert.False(saleAfterRace.Status == SaleStatus.Completed && activeRequests > 0);
    }

    [PostgresIntegrationFact]
    public async Task Concurrent_duplicate_aftercare_requests_create_only_one_active_request()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid saleId;
        await using (var db = database.CreateContext())
            saleId = (await SeedSaleAsync(db, SaleStatus.PaidAwaitingMeeting, reserved: true)).SaleId;

        async Task<bool> Request()
        {
            await using var db = database.CreateContext();
            try { await CreateAftercare(db).RequestCancellationAsync(saleId, "customer", "Desistência", CancellationToken.None); return true; }
            catch (InvalidOperationException) { return false; }
        }
        var results = await Task.WhenAll(Request(), Request());
        await using var verify = database.CreateContext();
        Assert.Single(results, x => x);
        Assert.Single(await verify.SaleAftercareRequests.Where(x => x.SaleId == saleId && x.Status == SaleRequestStatus.Pending).ToListAsync());
    }

    private static SaleAftercareService CreateAftercare(ModaFacilDbContext db)
    {
        var clock = TimeProvider.System;
        return new SaleAftercareService(db, new PaymentService(db, clock),
            new ReservationService(db, clock, Options.Create(new StoreOptions())), clock);
    }

    [PostgresIntegrationFact]
    public async Task Concurrent_uploads_cannot_exceed_eight_images_or_leave_storage_orphans()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        Guid productId;
        await using (var db = database.CreateContext())
        {
            var now = DateTime.UtcNow;
            var category = new Category { Name = "Teste", Slug = "teste", CreatedAtUtc = now, UpdatedAtUtc = now };
            var product = new Product
            {
                Title = "Blusa", Description = "Teste", BrandName = "Loja", Category = category,
                Condition = ProductCondition.Bom, UnitPrice = 80m, CreatedByUserId = "admin", CreatedAtUtc = now, UpdatedAtUtc = now
            };
            db.Products.Add(product);
            for (var i = 0; i < 7; i++)
                db.ProductImages.Add(new ProductImage { Product = product, StorageKey = $"existing-{i}.png", ContentType = "image/png", SortOrder = i, SizeBytes = 16, CreatedAtUtc = now });
            await db.SaveChangesAsync();
            productId = product.Id;
        }

        var storage = new FakeProductImageStorage();
        async Task<bool> Upload()
        {
            await using var db = database.CreateContext();
            try
            {
                await new CatalogService(db, storage, TimeProvider.System).UploadImageAsync(
                    productId, "extra.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
                return true;
            }
            catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException or PostgresException) { return false; }
        }

        var results = await Task.WhenAll(Upload(), Upload());
        await using var verify = database.CreateContext();
        Assert.Single(results, x => x);
        Assert.Equal(8, await verify.ProductImages.CountAsync(x => x.ProductId == productId));
        Assert.Single(storage.Objects);
    }

    private static async Task<(Guid VariantId, Guid FirstOfferId, Guid SecondOfferId)> SeedOffersAsync(
        ModaFacilDbContext db, int stock)
    {
        var now = DateTime.UtcNow;
        var category = new Category { Name = "Teste", Slug = "teste", CreatedAtUtc = now, UpdatedAtUtc = now };
        var product = new Product
        {
            Title = "Blusa", Description = "Teste", BrandName = "Loja", Category = category,
            Condition = ProductCondition.Bom, UnitPrice = 80m, CreatedByUserId = "admin",
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var variant = new ProductVariant { Product = product, Size = "M", Color = "Azul", OnHandQuantity = stock };
        var firstConversation = new Conversation { Product = product, CustomerId = "one", Status = ConversationStatus.Open, CreatedAtUtc = now, LastMessageAtUtc = now };
        var secondConversation = new Conversation { Product = product, CustomerId = "two", Status = ConversationStatus.Open, CreatedAtUtc = now, LastMessageAtUtc = now };
        var first = new Offer { Conversation = firstConversation, ProductVariant = variant, CustomerId = "one", Quantity = 1, ProposedUnitPrice = 75m, CreatedAtUtc = now };
        var second = new Offer { Conversation = secondConversation, ProductVariant = variant, CustomerId = "two", Quantity = 1, ProposedUnitPrice = 76m, CreatedAtUtc = now };
        db.AddRange(product, firstConversation, secondConversation, first, second);
        await db.SaveChangesAsync();
        return (variant.Id, first.Id, second.Id);
    }

    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    private static async Task<(Guid SaleId, Guid VariantId)> SeedSaleAsync(
        ModaFacilDbContext db, SaleStatus status, bool reserved)
    {
        var now = DateTime.UtcNow;
        var category = new Category { Name = "Teste", Slug = "teste", CreatedAtUtc = now, UpdatedAtUtc = now };
        var product = new Product
        {
            Title = "Vestido", Description = "Teste", BrandName = "Loja", Category = category,
            Condition = ProductCondition.Excelente, UnitPrice = 80m, CreatedByUserId = "admin",
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var variant = new ProductVariant { Product = product, Size = "M", Color = "Verde", OnHandQuantity = 1, ReservedQuantity = reserved ? 1 : 0 };
        var conversation = new Conversation { Product = product, CustomerId = "customer", Status = ConversationStatus.Open, CreatedAtUtc = now, LastMessageAtUtc = now };
        var offer = new Offer { Conversation = conversation, ProductVariant = variant, CustomerId = "customer", Quantity = 1, ProposedUnitPrice = 80m, AcceptedUnitPrice = 80m, Status = OfferStatus.Accepted, CreatedAtUtc = now, DecisionAtUtc = now, DecidedByAdminId = "admin" };
        var sale = new Sale
        {
            OrderNumber = $"MF-{Guid.NewGuid():N}"[..23], Offer = offer, CustomerId = "customer", ProductVariant = variant,
            Quantity = 1, AcceptedUnitPrice = 80m, TotalAmount = 80m, Status = status, CreatedAtUtc = now
        };
        var reservation = new Reservation
        {
            Sale = sale, ProductVariant = variant, Quantity = 1, Status = reserved ? ReservationStatus.Active : ReservationStatus.ReleasedByAdmin,
            AcceptedAtUtc = now, ExpiresAtUtc = now.AddHours(1)
        };
        db.AddRange(product, conversation, offer, sale, reservation);
        await db.SaveChangesAsync();
        return (sale.Id, variant.Id);
    }
}
