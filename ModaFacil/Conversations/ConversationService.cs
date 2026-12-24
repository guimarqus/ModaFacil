using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ModaFacil.Catalog;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Conversations;

public sealed class ConversationService(
    ModaFacilDbContext db,
    IHubContext<ChatHub> hub,
    TimeProvider clock,
    ILogger<ConversationService> logger)
{
    public const int MaxMessageLength = 2000;

    public async Task<Conversation> GetOrCreateAsync(Guid productId, string customerId, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == productId && x.Status == ProductStatus.Published, cancellationToken)
            ?? throw new InvalidOperationException("Produto indisponível para conversa.");

        var existing = await db.Conversations
            .SingleOrDefaultAsync(x => x.ProductId == product.Id && x.CustomerId == customerId, cancellationToken);
        if (existing is not null)
            return existing;

        var now = clock.GetUtcNow().UtcDateTime;
        var conversation = new Conversation
        {
            ProductId = product.Id,
            CustomerId = customerId,
            Status = ConversationStatus.Open,
            CreatedAtUtc = now,
            LastMessageAtUtc = now
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);
        return conversation;
    }

    public async Task<Conversation?> GetAuthorizedAsync(
        Guid conversationId, string userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var conversation = await db.Conversations.AsNoTracking()
            .Include(x => x.Product)!.ThenInclude(p => p!.Variants)
            .SingleOrDefaultAsync(x => x.Id == conversationId, cancellationToken);
        if (conversation is null) return null;
        if (!isAdmin && conversation.CustomerId != userId)
            throw new UnauthorizedAccessException("Você não tem acesso a esta conversa.");
        return conversation;
    }

    public async Task<IReadOnlyList<Conversation>> ListForCustomerAsync(string customerId, CancellationToken cancellationToken)
        => await db.Conversations.AsNoTracking()
            .Include(x => x.Product)
            .Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.LastMessageAtUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Conversation>> ListForAdminAsync(CancellationToken cancellationToken)
        => await db.Conversations.AsNoTracking()
            .Include(x => x.Product)
            .OrderByDescending(x => x.LastMessageAtUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Message>> GetMessagesAsync(
        Guid conversationId, string userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var conversation = await db.Conversations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == conversationId, cancellationToken)
            ?? throw new InvalidOperationException("Conversa não encontrada.");
        if (!isAdmin && conversation.CustomerId != userId)
            throw new UnauthorizedAccessException("Você não tem acesso a esta conversa.");

        return await db.Messages.AsNoTracking()
            .Where(x => x.ConversationId == conversationId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<Message> SendMessageAsync(
        Guid conversationId, string senderUserId, bool isAdmin, string body, CancellationToken cancellationToken)
    {
        var trimmed = (body ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            throw new ArgumentException("A mensagem não pode estar vazia.", nameof(body));
        if (trimmed.Length > MaxMessageLength)
            throw new ArgumentException($"A mensagem deve ter no máximo {MaxMessageLength} caracteres.", nameof(body));

        var conversation = await db.Conversations
            .SingleOrDefaultAsync(x => x.Id == conversationId, cancellationToken)
            ?? throw new InvalidOperationException("Conversa não encontrada.");
        if (!isAdmin && conversation.CustomerId != senderUserId)
            throw new UnauthorizedAccessException("Você não tem acesso a esta conversa.");

        var now = clock.GetUtcNow().UtcDateTime;
        var message = new Message
        {
            ConversationId = conversationId,
            SenderUserId = senderUserId,
            Body = trimmed,
            CreatedAtUtc = now
        };
        conversation.LastMessageAtUtc = now;
        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await hub.Clients.Group(ChatHub.GroupName(conversationId))
                .SendAsync("ReceiveMessage", new { message.Id, message.ConversationId, message.SenderUserId, message.Body, message.CreatedAtUtc }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Mensagem {MessageId} persistida, mas a transmissao em tempo real falhou.", message.Id);
        }

        return message;
    }
}
