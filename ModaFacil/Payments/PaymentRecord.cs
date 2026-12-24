using ModaFacil.Sales;

namespace ModaFacil.Payments;

public enum PaymentChannel
{
    WhatsApp = 0,
    Presencial = 1
}

public enum PaymentRecordStatus
{
    Confirmed = 0,
    RefundRecorded = 1
}

public static class PaymentExtensions
{
    public static string ToDisplayName(this PaymentChannel channel) => channel switch
    {
        PaymentChannel.WhatsApp => "WhatsApp",
        PaymentChannel.Presencial => "Presencial",
        _ => channel.ToString()
    };

    public static string ToDisplayName(this PaymentRecordStatus status) => status switch
    {
        PaymentRecordStatus.Confirmed => "Confirmado",
        PaymentRecordStatus.RefundRecorded => "Reembolso registrado",
        _ => status.ToString()
    };
}

public sealed class PaymentRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }
    public decimal Amount { get; set; }
    public PaymentChannel ArrangementChannel { get; set; }
    public string? Method { get; set; }
    public PaymentRecordStatus Status { get; set; } = PaymentRecordStatus.Confirmed;
    public string? ExternalReference { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public required string RecordedByAdminId { get; set; }
    public DateTime? RefundRecordedAtUtc { get; set; }
    public string? RefundRecordedByAdminId { get; set; }
    public string? RefundReference { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
