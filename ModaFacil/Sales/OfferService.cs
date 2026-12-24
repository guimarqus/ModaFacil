using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Sales;

public sealed class OfferService(
    ModaFacilDbContext db,
    TimeProvider clock,
    IOptions<StoreOptions> storeOptions)
{
    private static readonly SemaphoreSlim InMemoryAcceptGate = new(1, 1);
    public async Task<Offer> CreateOfferAsync(
        Guid conversationId, string customerId, Guid productVariantId,
        int quantity, decimal proposedUnitPrice, CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A quantidade deve ser maior que zero.");
        if (proposedUnitPrice <= 0)
            throw new ArgumentOutOfRangeException(nameof(proposedUnitPrice), "O preço proposto deve ser maior que zero.");

        var conversation = await db.Conversations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == conversationId, cancellationToken)
            ?? throw new InvalidOperationException("Conversa não encontrada.");
        if (conversation.CustomerId != customerId)
            throw new UnauthorizedAccessException("Você não pode criar ofertas nesta conversa.");

        var variant = await db.ProductVariants.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == productVariantId && x.ProductId == conversation.ProductId, cancellationToken)
            ?? throw new InvalidOperationException("Variação inválida para este anúncio.");

        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (db.Database.IsRelational())
        {
            var product = await db.Products.FromSqlInterpolated(
                $"SELECT * FROM \"Products\" WHERE \"Id\" = {conversation.ProductId} FOR UPDATE")
                .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            if (product is null) throw new InvalidOperationException("Anuncio nao encontrado.");
        }

        var offer = new Offer
        {
            ConversationId = conversationId,
            ProductVariantId = variant.Id,
            CustomerId = customerId,
            Quantity = quantity,
            ProposedUnitPrice = decimal.Round(proposedUnitPrice, 2),
            Status = OfferStatus.Pending,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        };
        db.Offers.Add(offer);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return offer;
    }

    public async Task<IReadOnlyList<Offer>> ListForConversationAsync(
        Guid conversationId, string userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var conversation = await db.Conversations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == conversationId, cancellationToken)
            ?? throw new InvalidOperationException("Conversa não encontrada.");
        if (!isAdmin && conversation.CustomerId != userId)
            throw new UnauthorizedAccessException("Você não tem acesso a esta conversa.");

        return await db.Offers.AsNoTracking()
            .Include(x => x.ProductVariant)
            .Where(x => x.ConversationId == conversationId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<Offer> AcceptOfferAsync(Guid offerId, string adminUserId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expiresAtUtc = StoreOptions.CalculateEndOfDayUtc(now, storeOptions.Value.GetTimeZone());

        if (db.Database.IsRelational())
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var offer = await db.Offers.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == offerId, cancellationToken)
                ?? throw new InvalidOperationException("Oferta não encontrada.");
            if (offer.Status != OfferStatus.Pending)
                throw new InvalidOperationException("Somente ofertas pendentes podem ser aceitas.");

            var variantVersion = Guid.NewGuid();
            var variantRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "ProductVariants"
                SET "ReservedQuantity" = "ReservedQuantity" + {offer.Quantity}, "Version" = {variantVersion}
                WHERE "Id" = {offer.ProductVariantId} AND ("OnHandQuantity" - "ReservedQuantity") >= {offer.Quantity}
                """,
                cancellationToken);
            if (variantRows != 1)
                throw new InvalidOperationException("Estoque insuficiente para aceitar esta oferta.");

            var offerVersion = Guid.NewGuid();
            var offerRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "Offers"
                SET "Status" = {(int)OfferStatus.Accepted}, "AcceptedUnitPrice" = "ProposedUnitPrice", "DecisionAtUtc" = {now}, "DecidedByAdminId" = {adminUserId}, "Version" = {offerVersion}
                WHERE "Id" = {offer.Id} AND "Status" = 0
                """,
                cancellationToken);
            if (offerRows != 1)
                throw new InvalidOperationException("Somente ofertas pendentes podem ser aceitas.");

            var sale = BuildSale(offer, now);
            var reservation = BuildReservation(sale, offer, now, expiresAtUtc);
            db.Sales.Add(sale);
            db.Reservations.Add(reservation);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            offer.Status = OfferStatus.Accepted;
            offer.AcceptedUnitPrice = offer.ProposedUnitPrice;
            offer.DecisionAtUtc = now;
            offer.DecidedByAdminId = adminUserId;
            return offer;
        }

        await InMemoryAcceptGate.WaitAsync(cancellationToken);
        try
        {
            var offer = await db.Offers.SingleOrDefaultAsync(x => x.Id == offerId, cancellationToken)
                ?? throw new InvalidOperationException("Oferta não encontrada.");
            if (offer.Status != OfferStatus.Pending)
                throw new InvalidOperationException("Somente ofertas pendentes podem ser aceitas.");

            var variant = await db.ProductVariants.SingleOrDefaultAsync(x => x.Id == offer.ProductVariantId, cancellationToken)
                ?? throw new InvalidOperationException("Variação não encontrada.");
            if (variant.AvailableQuantity < offer.Quantity)
                throw new InvalidOperationException("Estoque insuficiente para aceitar esta oferta.");

            variant.ReservedQuantity += offer.Quantity;
            variant.Version = Guid.NewGuid();
            offer.Status = OfferStatus.Accepted;
            offer.AcceptedUnitPrice = offer.ProposedUnitPrice;
            offer.DecisionAtUtc = now;
            offer.DecidedByAdminId = adminUserId;
            offer.Version = Guid.NewGuid();

            var sale = BuildSale(offer, now);
            var reservation = BuildReservation(sale, offer, now, expiresAtUtc);
            db.Sales.Add(sale);
            db.Reservations.Add(reservation);
            await db.SaveChangesAsync(cancellationToken);
            return offer;
        }
        finally
        {
            InMemoryAcceptGate.Release();
        }
    }

    private static Sale BuildSale(Offer offer, DateTime now) => new()
    {
        OrderNumber = $"MF-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
        OfferId = offer.Id,
        CustomerId = offer.CustomerId,
        ProductVariantId = offer.ProductVariantId,
        Quantity = offer.Quantity,
        AcceptedUnitPrice = offer.ProposedUnitPrice,
        TotalAmount = decimal.Round(offer.ProposedUnitPrice * offer.Quantity, 2),
        Status = SaleStatus.ReservedAwaitingOrderDetails,
        CreatedAtUtc = now
    };

    private static Reservation BuildReservation(Sale sale, Offer offer, DateTime now, DateTime expiresAtUtc) => new()
    {
        SaleId = sale.Id,
        ProductVariantId = offer.ProductVariantId,
        Quantity = offer.Quantity,
        Status = ReservationStatus.Active,
        AcceptedAtUtc = now,
        ExpiresAtUtc = expiresAtUtc
    };

    public async Task<Offer> RejectOfferAsync(Guid offerId, string adminUserId, CancellationToken cancellationToken)
    {
        var offer = await db.Offers.SingleOrDefaultAsync(x => x.Id == offerId, cancellationToken)
            ?? throw new InvalidOperationException("Oferta não encontrada.");
        if (offer.Status != OfferStatus.Pending)
            throw new InvalidOperationException("Somente ofertas pendentes podem ser recusadas.");

        offer.Status = OfferStatus.Rejected;
        offer.DecisionAtUtc = clock.GetUtcNow().UtcDateTime;
        offer.DecidedByAdminId = adminUserId;
        offer.Version = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        return offer;
    }

    public async Task<Offer> CancelOfferByCustomerAsync(Guid offerId, string customerId, CancellationToken cancellationToken)
    {
        var offer = await db.Offers.SingleOrDefaultAsync(x => x.Id == offerId, cancellationToken)
            ?? throw new InvalidOperationException("Oferta não encontrada.");
        if (offer.CustomerId != customerId)
            throw new UnauthorizedAccessException("Você não pode cancelar esta oferta.");
        if (offer.Status != OfferStatus.Pending)
            throw new InvalidOperationException("Somente ofertas pendentes podem ser canceladas por este fluxo.");

        offer.Status = OfferStatus.CancelledByCustomer;
        offer.DecisionAtUtc = clock.GetUtcNow().UtcDateTime;
        offer.Version = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        return offer;
    }
}
