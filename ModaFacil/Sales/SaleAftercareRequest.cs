using ModaFacil.Catalog;

namespace ModaFacil.Sales;

public enum SaleRequestType { Cancellation = 0, Return = 1 }

public enum SaleRequestStatus
{
    Pending = 0,
    ApprovedAwaitingRefund = 1,
    Rejected = 2,
    RefundedAwaitingInspection = 3,
    ReceivedAwaitingInspection = 4,
    InspectedRestocked = 5,
    InspectedNotRestocked = 6,
    Cancelled = 7
}

public sealed class SaleAftercareRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }
    public required string CustomerId { get; set; }
    public SaleRequestType Type { get; set; }
    public SaleRequestStatus Status { get; set; } = SaleRequestStatus.Pending;
    public required string Reason { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? DecidedByAdminId { get; set; }
    public DateTime? ItemReceivedAtUtc { get; set; }
    public DateTime? InspectedAtUtc { get; set; }
    public string? InspectedByAdminId { get; set; }
    public ProductCondition? InspectedCondition { get; set; }
    public string? InspectionNotes { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
