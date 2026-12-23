using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Conversations;

namespace ModaFacil.Pages.Admin.Conversations;

[Authorize(Policy = "AdminOnly")]
public sealed class IndexModel(ConversationService conversations) : PageModel
{
    public IReadOnlyList<Conversation> Items { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
        => Items = await conversations.ListForAdminAsync(cancellationToken);
}
