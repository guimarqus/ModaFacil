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
            var updatedRes = await db.Database.ExecuteSqlRawAsync(
                """
                UPDATE "Reservations"
                SET "Status" = {0}, "ReleasedAtUtc" = {1}, "ReleasedByAdminId" = {2}, "ReleaseReason" = {3}, "Version" = {4}
                WHERE "Id" = {5} AND "Status" = 0
                """,
                [(int)targetStatus, now, adminUserId!, reason, Guid.NewGuid(), reservation.Id], cancellationToken);
            if (updatedRes != 1)
                throw new InvalidOperationException("A reserva já foi alterada.");

            await db.Database.ExecuteSqlRawAsync(
                """
                UPDATE "ProductVariants"
                SET "ReservedQuantity" = GREATEST(0, "ReservedQuantity" - {0}), "Version" = {1}
                WHERE "Id" = {2}
                """,
                [reservation.Quantity, Guid.NewGuid(), reservation.ProductVariantId], cancellationToken);

            await db.Database.ExecuteSqlRawAsync(
                """
                UPDATE "Sales"
                SET "Status" = {0}, "CancelledAtUtc" = {1}
                WHERE "Id" = {2}
                """,
                [(int)SaleStatus.Cancelled, now, reservation.SaleId], cancellationToken);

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
