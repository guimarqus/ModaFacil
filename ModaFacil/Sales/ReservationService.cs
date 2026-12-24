using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Sales;

public sealed record OrderConfirmationResult(Sale Sale, string WhatsAppUrl);

public sealed class ReservationService(
    ModaFacilDbContext db,
    TimeProvider clock,
    IOptions<StoreOptions> storeOptions)
{
    public async Task<OrderConfirmationResult> ConfirmOrderAsync(
        Guid saleId, string customerId, string meetingLocation, CancellationToken cancellationToken)
    {
        var location = (meetingLocation ?? string.Empty).Trim();
        if (location.Length == 0)
            throw new ArgumentException("Informe o local para retirada ou encontro.", nameof(meetingLocation));
        if (location.Length > 240)
            throw new ArgumentException("O local deve ter no máximo 240 caracteres.", nameof(meetingLocation));

        var saleQuery = db.Database.IsRelational() ? db.Sales.AsNoTracking() : db.Sales;
        var sale = await saleQuery
            .Include(x => x.ProductVariant)!.ThenInclude(v => v!.Product)
            .Include(x => x.Reservation)
            .SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken)
            ?? throw new InvalidOperationException("Pedido não encontrado.");
        if (sale.CustomerId != customerId)
            throw new UnauthorizedAccessException("Você não pode confirmar este pedido.");
        if (sale.Status is not (SaleStatus.ReservedAwaitingOrderDetails or SaleStatus.OrderConfirmedWhatsAppReady or SaleStatus.AwaitingExternalPayment))
            throw new InvalidOperationException("Este pedido não pode ser confirmado no estado atual.");
        if (sale.Reservation is not { Status: ReservationStatus.Active })
            throw new InvalidOperationException("A reserva deste pedido não está ativa.");

        var confirmedAtUtc = sale.OrderConfirmedAtUtc ?? clock.GetUtcNow().UtcDateTime;
        if (db.Database.IsRelational())
        {
            var changed = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "Sales"
                SET "MeetingLocation" = {location}, "OrderConfirmedAtUtc" = COALESCE("OrderConfirmedAtUtc", {confirmedAtUtc}), "Status" = {(int)SaleStatus.AwaitingExternalPayment}
                WHERE "Id" = {saleId} AND "CustomerId" = {customerId}
                  AND "Status" IN ({(int)SaleStatus.ReservedAwaitingOrderDetails}, {(int)SaleStatus.OrderConfirmedWhatsAppReady}, {(int)SaleStatus.AwaitingExternalPayment})
                  AND EXISTS (SELECT 1 FROM "Reservations" WHERE "SaleId" = {saleId} AND "Status" = {(int)ReservationStatus.Active})
                """, cancellationToken);
            if (changed != 1)
                throw new InvalidOperationException("O pedido ou a reserva mudou de estado. Atualize a conversa.");
        }
        else
        {
            sale.MeetingLocation = location;
            sale.OrderConfirmedAtUtc = confirmedAtUtc;
            sale.Status = SaleStatus.AwaitingExternalPayment;
            await db.SaveChangesAsync(cancellationToken);
        }
        sale.MeetingLocation = location;
        sale.OrderConfirmedAtUtc = confirmedAtUtc;
        sale.Status = SaleStatus.AwaitingExternalPayment;

        var variation = sale.ProductVariant is null ? "-" : $"{sale.ProductVariant.Size} / {sale.ProductVariant.Color}";
        var title = sale.ProductVariant?.Product?.Title ?? "Produto";
        var url = WhatsAppOrderLinkBuilder.Build(
            storeOptions.Value.WhatsAppNumber,
            sale.OrderNumber,
            title,
            sale.AcceptedUnitPrice,
            variation,
            sale.Quantity,
            location);
        return new OrderConfirmationResult(sale, url);
    }

    public string? BuildWhatsAppUrlIfConfirmed(Sale sale)
    {
        if (string.IsNullOrWhiteSpace(sale.MeetingLocation) || sale.ProductVariant?.Product is null)
            return null;
        return WhatsAppOrderLinkBuilder.Build(
            storeOptions.Value.WhatsAppNumber,
            sale.OrderNumber,
            sale.ProductVariant.Product.Title,
            sale.AcceptedUnitPrice,
            $"{sale.ProductVariant.Size} / {sale.ProductVariant.Color}",
            sale.Quantity,
            sale.MeetingLocation);
    }

    public async Task<IReadOnlyList<Sale>> ListSalesForConversationAsync(
        Guid conversationId, string userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var conversation = await db.Conversations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == conversationId, cancellationToken)
            ?? throw new InvalidOperationException("Conversa não encontrada.");
        if (!isAdmin && conversation.CustomerId != userId)
            throw new UnauthorizedAccessException("Você não tem acesso a esta conversa.");

        return await db.Sales.AsNoTracking()
            .Include(x => x.Reservation)
            .Include(x => x.ProductVariant)!.ThenInclude(v => v!.Product)
            .Include(x => x.Offer)
            .Where(x => x.Offer != null && x.Offer.ConversationId == conversationId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<Reservation> ReleaseByAdminAsync(
        Guid reservationId, string adminUserId, string reason, CancellationToken cancellationToken)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (trimmedReason.Length == 0)
            throw new ArgumentException("Informe o motivo da liberação.", nameof(reason));
        if (trimmedReason.Length > 300)
            throw new ArgumentException("O motivo da liberação deve ter no máximo 300 caracteres.", nameof(reason));

        var reservation = await db.Reservations
            .Include(x => x.Sale)
            .SingleOrDefaultAsync(x => x.Id == reservationId, cancellationToken)
            ?? throw new InvalidOperationException("Reserva não encontrada.");
        if (reservation.Status != ReservationStatus.Active)
            throw new InvalidOperationException("Somente reservas ativas podem ser liberadas.");

        await ReleaseStockAndCancelSaleAsync(
            reservation, ReservationStatus.ReleasedByAdmin, adminUserId, trimmedReason, cancellationToken);
        return reservation;
    }

    public async Task<Reservation> CancelByCustomerBeforePaymentAsync(
        Guid reservationId, string customerId, CancellationToken cancellationToken)
    {
        var reservation = await db.Reservations
            .Include(x => x.Sale)
            .SingleOrDefaultAsync(x => x.Id == reservationId, cancellationToken)
            ?? throw new InvalidOperationException("Reserva não encontrada.");
        if (reservation.Sale is null || reservation.Sale.CustomerId != customerId)
            throw new UnauthorizedAccessException("Você não pode cancelar esta reserva.");
        if (reservation.Status != ReservationStatus.Active)
            throw new InvalidOperationException("Somente reservas ativas podem ser canceladas.");
        if (reservation.Sale.Status is SaleStatus.PaidAwaitingMeeting or SaleStatus.Completed)
            throw new InvalidOperationException("Não é possível cancelar diretamente após o pagamento.");

        await ReleaseStockAndCancelSaleAsync(
            reservation, ReservationStatus.ReleasedByCustomerCancellation, null, "Cancelado pelo comprador antes do pagamento.", cancellationToken);
        return reservation;
    }

    private async Task ReleaseStockAndCancelSaleAsync(
        Reservation reservation, ReservationStatus targetStatus, string? adminUserId, string reason, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var tx = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        if (await db.PaymentRecords.AnyAsync(
            x => x.SaleId == reservation.SaleId && x.Status == ModaFacil.Payments.PaymentRecordStatus.Confirmed,
            cancellationToken))
            throw new InvalidOperationException("Pedido pago precisa seguir o fluxo de cancelamento e reembolso.");

        if (db.Database.IsRelational())
        {
            var newVersion = Guid.NewGuid();
            var updatedRes = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "Reservations"
                SET "Status" = {(int)targetStatus}, "ReleasedAtUtc" = {now}, "ReleasedByAdminId" = {adminUserId}, "ReleaseReason" = {reason}, "Version" = {newVersion}
                WHERE "Id" = {reservation.Id} AND "Status" = 0
                """,
                cancellationToken);
            if (updatedRes != 1)
                throw new InvalidOperationException("A reserva já foi alterada.");
            var reservationEntry = db.Entry(reservation);
            reservationEntry.Property(x => x.Version).OriginalValue = newVersion;
            reservation.Version = newVersion;

            var saleUpdated = targetStatus == ReservationStatus.ReleasedByCustomerCancellation
                ? await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE "Sales"
                    SET "Status" = {(int)SaleStatus.Cancelled}, "CancelledAtUtc" = {now}
                    WHERE "Id" = {reservation.SaleId} AND "Status" NOT IN (3, 4, 5)
                    """,
                    cancellationToken)
                : await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE "Sales"
                    SET "Status" = {(int)SaleStatus.Cancelled}, "CancelledAtUtc" = {now}
                    WHERE "Id" = {reservation.SaleId} AND "Status" <> 5
                      AND NOT EXISTS (SELECT 1 FROM "PaymentRecords" WHERE "SaleId" = {reservation.SaleId} AND "Status" = {(int)ModaFacil.Payments.PaymentRecordStatus.Confirmed})
                    """,
                    cancellationToken);
            if (saleUpdated != 1)
                throw new InvalidOperationException("O estado do pedido não permite liberar esta reserva.");

            var variantVersion = Guid.NewGuid();
            var variantUpdated = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "ProductVariants"
                SET "ReservedQuantity" = "ReservedQuantity" - {reservation.Quantity}, "Version" = {variantVersion}
                WHERE "Id" = {reservation.ProductVariantId} AND "ReservedQuantity" >= {reservation.Quantity}
                """,
                cancellationToken);
            if (variantUpdated != 1)
                throw new InvalidOperationException("Saldo reservado inconsistente. A reserva não foi liberada.");

            if (tx is not null) await tx.CommitAsync(cancellationToken);
            reservation.Status = targetStatus;
            reservation.ReleasedAtUtc = now;
            reservation.ReleasedByAdminId = adminUserId;
            reservation.ReleaseReason = reason;
            if (reservation.Sale is not null)
            {
                reservation.Sale.Status = SaleStatus.Cancelled;
                reservation.Sale.CancelledAtUtc = now;
            }
            return;
        }

        var variant = await db.ProductVariants.SingleAsync(x => x.Id == reservation.ProductVariantId, cancellationToken);
        if (variant.ReservedQuantity < reservation.Quantity)
            throw new InvalidOperationException("Saldo reservado inconsistente. A reserva não foi liberada.");
        variant.ReservedQuantity -= reservation.Quantity;
        variant.Version = Guid.NewGuid();
        reservation.Status = targetStatus;
        reservation.ReleasedAtUtc = now;
        reservation.ReleasedByAdminId = adminUserId;
        reservation.ReleaseReason = reason;
        reservation.Version = Guid.NewGuid();
        if (reservation.Sale is not null)
        {
            reservation.Sale.Status = SaleStatus.Cancelled;
            reservation.Sale.CancelledAtUtc = now;
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
