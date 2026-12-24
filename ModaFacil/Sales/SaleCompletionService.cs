using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Sales;

public sealed class SaleCompletionService(ModaFacilDbContext db, TimeProvider clock)
{
    public async Task SetMeetingLocationAsync(Guid saleId, string adminUserId, string location, CancellationToken cancellationToken)
    {
        var value = (location ?? string.Empty).Trim();
        if (value.Length is 0 or > 240)
            throw new ArgumentException("Informe o local combinado (até 240 caracteres).", nameof(location));

        var sale = await db.Sales.AsNoTracking().SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken)
            ?? throw new InvalidOperationException("Pedido não encontrado.");
        if (sale.Status != SaleStatus.PaidAwaitingMeeting)
            throw new InvalidOperationException("O local só pode ser atualizado antes da conclusão e após o pagamento.");

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (db.Database.IsRelational())
        {
            var changed = await db.Sales.Where(x => x.Id == saleId && x.Status == SaleStatus.PaidAwaitingMeeting)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.MeetingLocation, value), cancellationToken);
            if (changed != 1) throw new InvalidOperationException("O pedido já mudou de estado.");
        }
        else
        {
            var tracked = await db.Sales.SingleAsync(x => x.Id == saleId, cancellationToken);
            if (tracked.Status != SaleStatus.PaidAwaitingMeeting) throw new InvalidOperationException("O pedido já mudou de estado.");
            tracked.MeetingLocation = value;
        }
        db.SaleEvents.Add(NewEvent(saleId, "MeetingLocationUpdated", adminUserId, value));
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public async Task<Sale> CompleteAsync(Guid saleId, string adminUserId, CancellationToken cancellationToken)
    {
        var sale = await db.Sales.Include(x => x.Reservation)
            .SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken)
            ?? throw new InvalidOperationException("Pedido não encontrado.");
        if (sale.Status == SaleStatus.Completed)
            return sale;
        if (sale.Status != SaleStatus.PaidAwaitingMeeting || sale.Reservation is not { Status: ReservationStatus.Active })
            throw new InvalidOperationException("Somente pedido pago com reserva ativa pode ser concluído.");
        if (await db.SaleAftercareRequests.AnyAsync(x => x.SaleId == saleId && x.Type == SaleRequestType.Cancellation
            && (x.Status == SaleRequestStatus.Pending || x.Status == SaleRequestStatus.ApprovedAwaitingRefund), cancellationToken))
            throw new InvalidOperationException("Há um pedido de cancelamento em análise ou aguardando reembolso.");
        if (string.IsNullOrWhiteSpace(sale.MeetingLocation))
            throw new InvalidOperationException("Registre o local combinado antes de concluir a venda.");

        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (db.Database.IsRelational())
        {
            var variantRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"ProductVariants\" SET \"OnHandQuantity\" = \"OnHandQuantity\" - {sale.Quantity}, \"ReservedQuantity\" = \"ReservedQuantity\" - {sale.Quantity}, \"Version\" = {Guid.NewGuid()} WHERE \"Id\" = {sale.ProductVariantId} AND \"OnHandQuantity\" >= {sale.Quantity} AND \"ReservedQuantity\" >= {sale.Quantity}", cancellationToken);
            var reservationRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"Reservations\" SET \"Status\" = {(int)ReservationStatus.ConvertedToCompletedSale}, \"Version\" = {Guid.NewGuid()} WHERE \"SaleId\" = {sale.Id} AND \"Status\" = {(int)ReservationStatus.Active}", cancellationToken);
            var saleRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"Sales\" SET \"Status\" = {(int)SaleStatus.Completed}, \"CompletedAtUtc\" = {now}, \"CompletedByAdminId\" = {adminUserId} WHERE \"Id\" = {sale.Id} AND \"Status\" = {(int)SaleStatus.PaidAwaitingMeeting} AND \"MeetingLocation\" IS NOT NULL AND length(trim(\"MeetingLocation\")) > 0 AND NOT EXISTS (SELECT 1 FROM \"SaleAftercareRequests\" WHERE \"SaleId\" = {sale.Id} AND \"Type\" = {(int)SaleRequestType.Cancellation} AND \"Status\" IN ({(int)SaleRequestStatus.Pending}, {(int)SaleRequestStatus.ApprovedAwaitingRefund}))", cancellationToken);
            if (variantRows != 1 || reservationRows != 1 || saleRows != 1)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                var current = await db.Sales.AsNoTracking().SingleAsync(x => x.Id == saleId, cancellationToken);
                if (current.Status == SaleStatus.Completed) return current;
                throw new InvalidOperationException("O pedido ou o estoque foi alterado por outra operação.");
            }
        }
        else
        {
            var variant = await db.ProductVariants.SingleAsync(x => x.Id == sale.ProductVariantId, cancellationToken);
            if (variant.OnHandQuantity < sale.Quantity || variant.ReservedQuantity < sale.Quantity)
                throw new InvalidOperationException("Saldo de estoque inconsistente.");
            variant.OnHandQuantity -= sale.Quantity;
            variant.ReservedQuantity -= sale.Quantity;
            variant.Version = Guid.NewGuid();
            sale.Reservation!.Status = ReservationStatus.ConvertedToCompletedSale;
            sale.Reservation.Version = Guid.NewGuid();
            sale.Status = SaleStatus.Completed;
            sale.CompletedAtUtc = now;
            sale.CompletedByAdminId = adminUserId;
        }

        if (db.Database.IsRelational()) db.ChangeTracker.Clear();
        db.SaleEvents.Add(NewEvent(saleId, "SaleCompleted", adminUserId, null));
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return await db.Sales.AsNoTracking().SingleAsync(x => x.Id == saleId, cancellationToken);
    }

    public async Task<Dictionary<Guid, List<SaleEvent>>> ListEventsBySaleIdsAsync(
        IEnumerable<Guid> saleIds, CancellationToken cancellationToken)
    {
        var ids = saleIds.ToList();
        if (ids.Count == 0) return [];
        var events = await db.SaleEvents.AsNoTracking().Where(x => ids.Contains(x.SaleId))
            .OrderBy(x => x.OccurredAtUtc).ToListAsync(cancellationToken);
        return events.GroupBy(x => x.SaleId).ToDictionary(x => x.Key, x => x.ToList());
    }

    private SaleEvent NewEvent(Guid saleId, string type, string actorUserId, string? details) => new()
    {
        SaleId = saleId,
        Type = type,
        ActorUserId = actorUserId,
        Details = details,
        OccurredAtUtc = clock.GetUtcNow().UtcDateTime
    };
}
