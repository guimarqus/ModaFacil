using ModaFacil.Catalog;
using ModaFacil.Conversations;

namespace ModaFacil.Sales;

public enum OfferStatus
{
    Pending = 0,
    Accepted = 1,
    Rejected = 2,
    CancelledByCustomer = 3
}

public static class OfferStatusExtensions
{
    public static string ToDisplayName(this OfferStatus status) => status switch
    {
        OfferStatus.Pending => "Pendente",
        OfferStatus.Accepted => "Aceita",
        OfferStatus.Rejected => "Recusada",
        OfferStatus.CancelledByCustomer => "Cancelada pelo cliente",
        _ => status.ToString()
    };
}

public sealed class Offer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public Conversation? Conversation { get; set; }
    public Guid ProductVariantId { get; set; }
    public ProductVariant? ProductVariant { get; set; }
    public required string CustomerId { get; set; }
    public int Quantity { get; set; }
    public decimal ProposedUnitPrice { get; set; }
    public decimal? AcceptedUnitPrice { get; set; }
    public OfferStatus Status { get; set; } = OfferStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? DecisionAtUtc { get; set; }
    public string? DecidedByAdminId { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
