using ModaFacil.Catalog;

namespace ModaFacil.Conversations;

public enum ConversationStatus
{
    Open = 0,
    Closed = 1
}

public sealed class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public required string CustomerId { get; set; }
    public ConversationStatus Status { get; set; } = ConversationStatus.Open;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastMessageAtUtc { get; set; }
    public List<Message> Messages { get; set; } = [];
}

public sealed class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public Conversation? Conversation { get; set; }
    public required string SenderUserId { get; set; }
    public required string Body { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
