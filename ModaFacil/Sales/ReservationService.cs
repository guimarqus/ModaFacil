using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Sales;

public sealed class ReservationService(ModaFacilDbContext db, TimeProvider clock)
{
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
            .Include(x => x.ProductVariant)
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
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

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
                    """,
                    cancellationToken);
            if (saleUpdated != 1)
                throw new InvalidOperationException("O estado do pedido não permite liberar esta reserva.");

            var variantVersion = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE "ProductVariants"
                SET "ReservedQuantity" = GREATEST(0, "ReservedQuantity" - {reservation.Quantity}), "Version" = {variantVersion}
                WHERE "Id" = {reservation.ProductVariantId}
                """,
                cancellationToken);

            if (tx is not null) await tx.CommitAsync(cancellationToken);
            db.ChangeTracker.Clear();
            reservation.Status = targetStatus;
            reservation.ReleasedAtUtc = now;
            reservation.ReleasedByAdminId = adminUserId;
            reservation.ReleaseReason = reason;
            return;
        }

        var variant = await db.ProductVariants.SingleAsync(x => x.Id == reservation.ProductVariantId, cancellationToken);
        variant.ReservedQuantity = Math.Max(0, variant.ReservedQuantity - reservation.Quantity);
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
