using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Sales;

namespace ModaFacil.Payments;

public sealed class PaymentService(ModaFacilDbContext db, TimeProvider clock)
{
    public async Task<PaymentRecord> RecordExternalPaymentAsync(
        Guid saleId,
        string adminUserId,
        decimal amount,
        PaymentChannel channel,
        string? method,
        string? externalReference,
        CancellationToken cancellationToken)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor do pagamento deve ser maior que zero.");
        if (!Enum.IsDefined(channel))
            throw new ArgumentOutOfRangeException(nameof(channel), "Canal de pagamento inválido.");
        method = NormalizeOptional(method, 60, nameof(method));
        externalReference = NormalizeOptional(externalReference, 120, nameof(externalReference));

        var sale = await db.Sales
            .Include(x => x.Reservation)
            .SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken)
            ?? throw new InvalidOperationException("Pedido não encontrado.");
        if (sale.Status is not (SaleStatus.OrderConfirmedWhatsAppReady or SaleStatus.AwaitingExternalPayment)
            || sale.Reservation is not { Status: ReservationStatus.Active })
            throw new InvalidOperationException("O pagamento só pode ser registrado para um pedido confirmado com reserva ativa.");
        if (decimal.Round(amount, 2) != sale.TotalAmount)
            throw new InvalidOperationException($"O valor informado deve ser igual ao total acordado (R$ {sale.TotalAmount:N2}).");

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (db.Database.IsRelational())
        {
            var changed = await db.Sales
                .Where(x => x.Id == saleId
                    && (x.Status == SaleStatus.OrderConfirmedWhatsAppReady || x.Status == SaleStatus.AwaitingExternalPayment)
                    && x.Reservation != null && x.Reservation.Status == ReservationStatus.Active
                    && !db.PaymentRecords.Any(p => p.SaleId == saleId))
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, SaleStatus.PaidAwaitingMeeting), cancellationToken);
            if (changed != 1)
                throw new InvalidOperationException("O pagamento já foi registrado ou o pedido não está elegível.");
            sale.Status = SaleStatus.PaidAwaitingMeeting;
        }
        else
        {
            if (await db.PaymentRecords.AnyAsync(x => x.SaleId == saleId, cancellationToken))
                throw new InvalidOperationException("Já existe um pagamento registrado para este pedido.");
            sale.Status = SaleStatus.PaidAwaitingMeeting;
        }

        var record = new PaymentRecord
        {
            SaleId = saleId,
            Amount = sale.TotalAmount,
            ArrangementChannel = channel,
            Method = method,
            ExternalReference = externalReference,
            Status = PaymentRecordStatus.Confirmed,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            RecordedByAdminId = adminUserId
        };
        db.PaymentRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return record;
    }

    public async Task<PaymentRecord> RecordExternalRefundAsync(
        Guid paymentRecordId,
        string adminUserId,
        string? refundReference,
        CancellationToken cancellationToken)
    {
        var record = await db.PaymentRecords.SingleOrDefaultAsync(x => x.Id == paymentRecordId, cancellationToken)
            ?? throw new InvalidOperationException("Registro de pagamento não encontrado.");
        if (record.Status == PaymentRecordStatus.RefundRecorded)
            throw new InvalidOperationException("O reembolso já foi registrado para este pagamento.");

        record.Status = PaymentRecordStatus.RefundRecorded;
        record.RefundRecordedAtUtc = clock.GetUtcNow().UtcDateTime;
        record.RefundRecordedByAdminId = adminUserId;
        record.RefundReference = NormalizeOptional(refundReference, 120, nameof(refundReference));
        record.Version = Guid.NewGuid();
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("O reembolso já foi registrado por outra operação.");
        }
        return record;
    }

    public async Task<Dictionary<Guid, List<PaymentRecord>>> ListBySaleIdsAsync(
        IEnumerable<Guid> saleIds, CancellationToken cancellationToken)
    {
        var ids = saleIds.ToList();
        if (ids.Count == 0) return [];
        var records = await db.PaymentRecords.AsNoTracking()
            .Where(x => ids.Contains(x.SaleId))
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        return records.GroupBy(x => x.SaleId).ToDictionary(g => g.Key, g => g.ToList());
    }

    private static string? NormalizeOptional(string? value, int maxLength, string parameterName)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (trimmed?.Length > maxLength)
            throw new ArgumentException($"O campo deve ter no máximo {maxLength} caracteres.", parameterName);
        return trimmed;
    }
}
