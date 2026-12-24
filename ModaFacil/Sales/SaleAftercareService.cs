using Microsoft.EntityFrameworkCore;
using ModaFacil.Catalog;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Payments;
using Npgsql;

namespace ModaFacil.Sales;

public sealed class SaleAftercareService(
    ModaFacilDbContext db,
    PaymentService payments,
    ReservationService reservations,
    TimeProvider clock)
{
    public async Task<SaleAftercareRequest> RequestCancellationAsync(
        Guid saleId, string customerId, string reason, CancellationToken cancellationToken)
        => await RequestAsync(saleId, customerId, reason, SaleRequestType.Cancellation, SaleStatus.PaidAwaitingMeeting, cancellationToken);

    public async Task<SaleAftercareRequest> RequestReturnAsync(
        Guid saleId, string customerId, string reason, CancellationToken cancellationToken)
        => await RequestAsync(saleId, customerId, reason, SaleRequestType.Return, SaleStatus.Completed, cancellationToken);

    public async Task<SaleAftercareRequest> DecideAsync(
        Guid requestId, string adminUserId, bool approve, CancellationToken cancellationToken)
    {
        var request = await db.SaleAftercareRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken)
            ?? throw new InvalidOperationException("Solicitacao nao encontrada.");
        if (request.Status != SaleRequestStatus.Pending)
            throw new InvalidOperationException("Somente solicitaÃ§Ãµes pendentes podem ser decididas.");

        request.Status = approve ? SaleRequestStatus.ApprovedAwaitingRefund : SaleRequestStatus.Rejected;
        request.DecidedAtUtc = clock.GetUtcNow().UtcDateTime;
        request.DecidedByAdminId = adminUserId;
        request.Version = Guid.NewGuid();
        db.SaleEvents.Add(NewEvent(request.SaleId, approve ? "AftercareApproved" : "AftercareRejected", adminUserId, request.Type.ToString()));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new InvalidOperationException("A solicitaÃ§Ã£o foi alterada por outra operaÃ§Ã£o."); }
        return request;
    }

    public async Task<SaleAftercareRequest> RecordRefundAsync(
        Guid requestId, string adminUserId, string? reference, CancellationToken cancellationToken)
    {
        var request = await db.SaleAftercareRequests.Include(x => x.Sale)
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken)
            ?? throw new InvalidOperationException("Solicitacao nao encontrada.");
        if (request.Status != SaleRequestStatus.ApprovedAwaitingRefund || request.Sale is null)
            throw new InvalidOperationException("A solicitaÃ§Ã£o precisa estar aprovada e aguardando reembolso.");

        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var payment = await db.PaymentRecords.SingleOrDefaultAsync(
            x => x.SaleId == request.SaleId && x.Status == PaymentRecordStatus.Confirmed, cancellationToken)
            ?? throw new InvalidOperationException("NÃ£o hÃ¡ pagamento confirmado para reembolsar.");
        await payments.RecordExternalRefundAsync(payment.Id, adminUserId, reference, cancellationToken);

        if (request.Type == SaleRequestType.Cancellation)
        {
            if (request.Sale.Status != SaleStatus.PaidAwaitingMeeting)
                throw new InvalidOperationException("O pedido nÃ£o pode mais ser cancelado neste estado.");
            var reservation = await db.Reservations.SingleOrDefaultAsync(x => x.SaleId == request.SaleId, cancellationToken)
                ?? throw new InvalidOperationException("Reserva do pedido nÃ£o encontrada.");
            await reservations.ReleaseByAdminAsync(reservation.Id, adminUserId, "Cancelamento aprovado apÃ³s reembolso externo.", cancellationToken);
            request.Status = SaleRequestStatus.Cancelled;
        }
        else
        {
            request.Status = SaleRequestStatus.RefundedAwaitingInspection;
        }

        request.Version = Guid.NewGuid();
        db.SaleEvents.Add(NewEvent(request.SaleId, "ExternalRefundRecorded", adminUserId, request.Type.ToString()));
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return request;
    }

    public async Task<SaleAftercareRequest> InspectReturnAsync(
        Guid requestId, string adminUserId, ProductCondition condition, bool restock, string? notes, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(condition)) throw new ArgumentOutOfRangeException(nameof(condition));
        var detail = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (detail?.Length > 1000) throw new ArgumentException("As observaÃ§Ãµes devem ter no mÃ¡ximo 1000 caracteres.", nameof(notes));
        var request = await db.SaleAftercareRequests.Include(x => x.Sale)
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken)
            ?? throw new InvalidOperationException("Solicitacao nao encontrada.");
        if (request.Status is SaleRequestStatus.InspectedRestocked or SaleRequestStatus.InspectedNotRestocked)
        {
            if ((request.Status == SaleRequestStatus.InspectedRestocked) == restock
                && request.InspectedCondition == condition && request.InspectionNotes == detail)
                return request;
            throw new InvalidOperationException("A devoluÃ§Ã£o jÃ¡ foi inspecionada.");
        }
        if (request.Type != SaleRequestType.Return || request.Status != SaleRequestStatus.ReceivedAwaitingInspection || request.Sale is null)
            throw new InvalidOperationException("A devoluÃ§Ã£o precisa estar reembolsada e aguardando inspeÃ§Ã£o.");

        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (restock && db.Database.IsRelational())
        {
            var changed = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"ProductVariants\" SET \"OnHandQuantity\" = \"OnHandQuantity\" + {request.Sale.Quantity}, \"Version\" = {Guid.NewGuid()} WHERE \"Id\" = {request.Sale.ProductVariantId}", cancellationToken);
            if (changed != 1) throw new InvalidOperationException("VariaÃ§Ã£o nÃ£o encontrada para reposiÃ§Ã£o.");
        }
        else if (restock)
        {
            var variant = await db.ProductVariants.SingleAsync(x => x.Id == request.Sale.ProductVariantId, cancellationToken);
            variant.OnHandQuantity += request.Sale.Quantity;
            variant.Version = Guid.NewGuid();
        }

        request.InspectedAtUtc = clock.GetUtcNow().UtcDateTime;
        request.InspectedByAdminId = adminUserId;
        request.InspectedCondition = condition;
        request.InspectionNotes = detail;
        request.Status = restock ? SaleRequestStatus.InspectedRestocked : SaleRequestStatus.InspectedNotRestocked;
        request.Version = Guid.NewGuid();
        db.SaleEvents.Add(NewEvent(request.SaleId, restock ? "ReturnInspectedRestocked" : "ReturnInspectedNotRestocked", adminUserId, detail));
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return request;
    }

    public async Task<Dictionary<Guid, List<SaleAftercareRequest>>> ListBySaleIdsAsync(
        IEnumerable<Guid> saleIds, CancellationToken cancellationToken)
    {
        var ids = saleIds.ToList();
        if (ids.Count == 0) return [];
        var requests = await db.SaleAftercareRequests.AsNoTracking().Where(x => ids.Contains(x.SaleId))
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(cancellationToken);
        return requests.GroupBy(x => x.SaleId).ToDictionary(x => x.Key, x => x.ToList());
    }

    public async Task<SaleAftercareRequest> RecordReturnReceivedAsync(
        Guid requestId, string adminUserId, CancellationToken cancellationToken)
    {
        var request = await db.SaleAftercareRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken)
            ?? throw new InvalidOperationException("Solicitacao nao encontrada.");
        if (request.Type != SaleRequestType.Return || request.Status != SaleRequestStatus.RefundedAwaitingInspection)
            throw new InvalidOperationException("A devolucao precisa estar reembolsada e aguardando recebimento.");
        request.ItemReceivedAtUtc = clock.GetUtcNow().UtcDateTime;
        request.Status = SaleRequestStatus.ReceivedAwaitingInspection;
        request.Version = Guid.NewGuid();
        db.SaleEvents.Add(NewEvent(request.SaleId, "ReturnReceived", adminUserId, null));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new InvalidOperationException("A devolucao foi alterada por outra operacao."); }
        return request;
    }

    private async Task<SaleAftercareRequest> RequestAsync(
        Guid saleId, string customerId, string reason, SaleRequestType type, SaleStatus requiredStatus, CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;
        var text = (reason ?? string.Empty).Trim();
        if (text.Length is 0 or > 1000) throw new ArgumentException("Informe o motivo (atÃ© 1000 caracteres).", nameof(reason));
        var saleQuery = db.Database.IsRelational()
            ? db.Sales.FromSqlInterpolated($"SELECT * FROM \"Sales\" WHERE \"Id\" = {saleId} FOR UPDATE").AsNoTracking()
            : db.Sales.AsNoTracking();
        var sale = await saleQuery.SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken)
            ?? throw new InvalidOperationException("Pedido nÃ£o encontrado.");
        if (sale.CustomerId != customerId) throw new UnauthorizedAccessException("VocÃª nÃ£o pode solicitar atendimento para este pedido.");
        if (sale.Status != requiredStatus) throw new InvalidOperationException("O pedido nÃ£o permite esta solicitaÃ§Ã£o no estado atual.");

        var active = await db.SaleAftercareRequests.AnyAsync(x => x.SaleId == saleId
            && x.Type == type && (x.Status == SaleRequestStatus.Pending || x.Status == SaleRequestStatus.ApprovedAwaitingRefund
                || x.Status == SaleRequestStatus.RefundedAwaitingInspection || x.Status == SaleRequestStatus.ReceivedAwaitingInspection), cancellationToken);
        if (active) throw new InvalidOperationException("JÃ¡ existe uma solicitaÃ§Ã£o em andamento para este pedido.");

        var request = new SaleAftercareRequest
        {
            SaleId = saleId,
            CustomerId = customerId,
            Type = type,
            Reason = text,
            RequestedAtUtc = clock.GetUtcNow().UtcDateTime
        };
        db.SaleAftercareRequests.Add(request);
        db.SaleEvents.Add(NewEvent(saleId, type == SaleRequestType.Cancellation ? "CancellationRequested" : "ReturnRequested", customerId, text));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateException or PostgresException)
        {
            throw new InvalidOperationException("O pedido mudou ou jÃƒÂ¡ existe uma solicitaÃƒÂ§ÃƒÂ£o em andamento. Atualize a conversa e tente novamente.", ex);
        }
        return request;
    }

    private SaleEvent NewEvent(Guid saleId, string type, string actor, string? details) => new()
    {
        SaleId = saleId,
        Type = type,
        ActorUserId = actor,
        Details = details,
        OccurredAtUtc = clock.GetUtcNow().UtcDateTime
    };
}
