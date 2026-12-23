using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ModaFacil.Accounts;

namespace ModaFacil.Conversations;

[Authorize]
public sealed class ChatHub(ConversationService conversations) : Hub
{
    public static string GroupName(Guid conversationId) => $"conversation:{conversationId:N}";

    public async Task JoinConversation(Guid conversationId)
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new HubException("Não autenticado.");
        var isAdmin = Context.User?.IsInRole(AccountRoles.Admin) == true;
        var conversation = await conversations.GetAuthorizedAsync(conversationId, userId, isAdmin, Context.ConnectionAborted)
            ?? throw new HubException("Conversa não encontrada.");
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(conversation.Id));
    }

    public async Task SendMessage(Guid conversationId, string body)
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new HubException("Não autenticado.");
        var isAdmin = Context.User?.IsInRole(AccountRoles.Admin) == true;
        await conversations.SendMessageAsync(conversationId, userId, isAdmin, body, Context.ConnectionAborted);
    }
}
