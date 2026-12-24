using ModaFacil.Catalog;

namespace ModaFacil.Sales;

public enum SaleStatus
{
    ReservedAwaitingOrderDetails = 0,
    OrderConfirmedWhatsAppReady = 1,
    AwaitingExternalPayment = 2,
    PaidAwaitingMeeting = 3,
    Completed = 4,
    Cancelled = 5
}

public enum ReservationStatus
{
    Active = 0,
    ReleasedByCustomerCancellation = 1,
    ReleasedByAdmin = 2,
    ConvertedToCompletedSale = 3
}

public static class SaleStatusExtensions
{
    public static string ToDisplayName(this SaleStatus status) => status switch
    {
        SaleStatus.ReservedAwaitingOrderDetails => "Reservado (aguardando dados do pedido)",
        SaleStatus.OrderConfirmedWhatsAppReady => "Pedido confirmado (WhatsApp pronto)",
        SaleStatus.AwaitingExternalPayment => "Aguardando pagamento externo",
        SaleStatus.PaidAwaitingMeeting => "Pago (aguardando encontro)",
        SaleStatus.Completed => "Concluída",
        SaleStatus.Cancelled => "Cancelada",
        _ => status.ToString()
    };

    public static string ToDisplayName(this ReservationStatus status) => status switch
    {
        ReservationStatus.Active => "Ativa",
        ReservationStatus.ReleasedByCustomerCancellation => "Cancelada pelo comprador",
        ReservationStatus.ReleasedByAdmin => "Liberada pela equipe",
        ReservationStatus.ConvertedToCompletedSale => "Convertida em venda concluída",
        _ => status.ToString()
    };
}

public sealed class Sale
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string OrderNumber { get; set; }
    public Guid OfferId { get; set; }
    public Offer? Offer { get; set; }
    public required string CustomerId { get; set; }
    public Guid ProductVariantId { get; set; }
    public ProductVariant? ProductVariant { get; set; }
    public int Quantity { get; set; }
    public decimal AcceptedUnitPrice { get; set; }
    public decimal TotalAmount { get; set; }
    public string? MeetingLocation { get; set; }
    public SaleStatus Status { get; set; } = SaleStatus.ReservedAwaitingOrderDetails;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? OrderConfirmedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? CompletedByAdminId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public Reservation? Reservation { get; set; }
    public List<SaleEvent> Events { get; set; } = [];
}

public sealed class SaleEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }
    public required string Type { get; set; }
    public required string ActorUserId { get; set; }
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

public sealed class Reservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }
    public Guid ProductVariantId { get; set; }
    public ProductVariant? ProductVariant { get; set; }
    public int Quantity { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Active;
    public DateTime AcceptedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public string? ReleasedByAdminId { get; set; }
    public string? ReleaseReason { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();

    public bool IsAwaitingManualRelease(DateTime utcNow)
        => Status == ReservationStatus.Active && ExpiresAtUtc <= utcNow;
}
