using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Accounts;
using ModaFacil.Conversations;

namespace ModaFacil.Pages.Conversations;

[Authorize(Policy = "CustomerVerified")]
public sealed class IndexModel(
    ConversationService conversations,
    UserManager<ApplicationUser> users) : PageModel
{
    public IReadOnlyList<Conversation> Items { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User)!;
        Items = await conversations.ListForCustomerAsync(userId, cancellationToken);
    }

    public async Task<IActionResult> OnPostStartAsync(Guid productId, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User)!;
        var conversation = await conversations.GetOrCreateAsync(productId, userId, cancellationToken);
        return RedirectToPage("Details", new { id = conversation.Id });
    }
}
