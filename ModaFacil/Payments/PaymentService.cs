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

        var sale = await db.Sales
            .Include(x => x.Reservation)
            .SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken)
            ?? throw new InvalidOperationException("Pedido não encontrado.");
        if (sale.Status is SaleStatus.Cancelled or SaleStatus.Completed)
            throw new InvalidOperationException("Não é possível registrar pagamento para pedido cancelado ou concluído.");
        if (decimal.Round(amount, 2) != sale.TotalAmount)
            throw new InvalidOperationException($"O valor informado deve ser igual ao total acordado (R$ {sale.TotalAmount:N2}).");

        var hasConfirmed = await db.PaymentRecords.AnyAsync(
            x => x.SaleId == saleId && x.Status == PaymentRecordStatus.Confirmed, cancellationToken);
        if (hasConfirmed)
            throw new InvalidOperationException("Já existe um pagamento confirmado para este pedido.");

        var record = new PaymentRecord
        {
            SaleId = saleId,
            Amount = sale.TotalAmount,
            ArrangementChannel = channel,
            Method = string.IsNullOrWhiteSpace(method) ? null : method.Trim(),
            ExternalReference = string.IsNullOrWhiteSpace(externalReference) ? null : externalReference.Trim(),
            Status = PaymentRecordStatus.Confirmed,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            RecordedByAdminId = adminUserId
        };
        sale.Status = SaleStatus.PaidAwaitingMeeting;
        db.PaymentRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);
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
        record.RefundReference = string.IsNullOrWhiteSpace(refundReference) ? null : refundReference.Trim();
        await db.SaveChangesAsync(cancellationToken);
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
}
