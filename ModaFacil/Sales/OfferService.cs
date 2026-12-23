using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Sales;

public sealed class OfferService(ModaFacilDbContext db, TimeProvider clock)
{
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
        var offer = await db.Offers.SingleOrDefaultAsync(x => x.Id == offerId, cancellationToken)
            ?? throw new InvalidOperationException("Oferta não encontrada.");
        if (offer.Status != OfferStatus.Pending)
            throw new InvalidOperationException("Somente ofertas pendentes podem ser aceitas.");

        offer.Status = OfferStatus.Accepted;
        offer.AcceptedUnitPrice = offer.ProposedUnitPrice;
        offer.DecisionAtUtc = clock.GetUtcNow().UtcDateTime;
        offer.DecidedByAdminId = adminUserId;
        offer.Version = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        return offer;
    }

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
