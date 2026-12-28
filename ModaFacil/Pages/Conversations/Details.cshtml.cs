using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Globalization;
using ModaFacil.Accounts;
using ModaFacil.Conversations;
using ModaFacil.Payments;
using ModaFacil.Sales;
using ModaFacil.Catalog;
using Npgsql;

namespace ModaFacil.Pages.Conversations;

[Authorize]
public sealed class DetailsModel(
    ConversationService conversations,
    OfferService offers,
    ReservationService reservations,
    PaymentService payments,
    SaleCompletionService completion,
    SaleAftercareService aftercare,
    UserManager<ApplicationUser> users,
    TimeProvider clock) : PageModel
{
    public Conversation Conversation { get; private set; } = null!;
    public IReadOnlyList<Message> Messages { get; private set; } = [];
    public IReadOnlyList<Offer> Offers { get; private set; } = [];
    public IReadOnlyList<Sale> Sales { get; private set; } = [];
    public Dictionary<Guid, List<PaymentRecord>> PaymentsBySale { get; private set; } = [];
    public Dictionary<Guid, string> WhatsAppLinks { get; private set; } = [];
    public Dictionary<Guid, IReadOnlyList<SaleAftercareRequest>> AftercareBySale { get; private set; } = [];
    public Dictionary<Guid, List<SaleEvent>> EventsBySale { get; private set; } = [];
    public DateTime NowUtc => clock.GetUtcNow().UtcDateTime;
    public bool IsAdmin => User.IsInRole(AccountRoles.Admin);
    public string CurrentUserId => users.GetUserId(User)!;

    [BindProperty] public string? MessageBody { get; set; }
    [BindProperty] public Guid OfferVariantId { get; set; }
    [BindProperty] public int OfferQuantity { get; set; } = 1;
    [BindProperty] public decimal OfferPrice { get; set; }
    [BindProperty] public string? ReleaseReason { get; set; }
    [BindProperty] public string? RequestReason { get; set; }
    [BindProperty] public string? MeetingLocation { get; set; }
    [BindProperty] public ProductCondition InspectionCondition { get; set; }
    [BindProperty] public bool Restock { get; set; }
    [BindProperty] public string? InspectionNotes { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    public async Task<IActionResult> OnPostSendMessageAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await conversations.SendMessageAsync(id, CurrentUserId, IsAdmin, MessageBody ?? "", cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostCreateOfferAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await offers.CreateOfferAsync(id, CurrentUserId, OfferVariantId, OfferQuantity, OfferPrice, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostAcceptOfferAsync(Guid id, Guid offerId, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await offers.AcceptOfferAsync(offerId, CurrentUserId, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostRejectOfferAsync(Guid id, Guid offerId, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await offers.RejectOfferAsync(offerId, CurrentUserId, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostCancelOfferAsync(Guid id, Guid offerId, CancellationToken cancellationToken)
    {
        try
        {
            await offers.CancelOfferByCustomerAsync(offerId, CurrentUserId, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostReleaseReservationAsync(Guid id, Guid reservationId, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await reservations.ReleaseByAdminAsync(reservationId, CurrentUserId, ReleaseReason ?? "", cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostCancelReservationAsync(Guid id, Guid reservationId, CancellationToken cancellationToken)
    {
        try
        {
            await reservations.CancelByCustomerBeforePaymentAsync(reservationId, CurrentUserId, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostConfirmOrderAsync(
        Guid id, Guid saleId, string? meetingLocation, CancellationToken cancellationToken)
    {
        try
        {
            await reservations.ConfirmOrderAsync(saleId, CurrentUserId, meetingLocation ?? "", cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostRecordPaymentAsync(
        Guid id, Guid saleId, string amount, PaymentChannel channel, string? method, string? externalReference, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        if (!decimal.TryParse(amount, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var parsedAmount))
        {
            ModelState.AddModelError(string.Empty, "Informe um valor válido para o pagamento.");
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }

        try
        {
            await payments.RecordExternalPaymentAsync(saleId, CurrentUserId, parsedAmount, channel, method, externalReference, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostSetMeetingLocationAsync(Guid id, Guid saleId, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await completion.SetMeetingLocationAsync(saleId, CurrentUserId, MeetingLocation ?? string.Empty, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostCompleteSaleAsync(Guid id, Guid saleId, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await completion.CompleteAsync(saleId, CurrentUserId, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostRequestCancellationAsync(Guid id, Guid saleId, CancellationToken cancellationToken)
        => await RequestAftercareAsync(id, () => aftercare.RequestCancellationAsync(saleId, CurrentUserId, RequestReason ?? string.Empty, cancellationToken), cancellationToken);

    public async Task<IActionResult> OnPostRequestReturnAsync(Guid id, Guid saleId, CancellationToken cancellationToken)
        => await RequestAftercareAsync(id, () => aftercare.RequestReturnAsync(saleId, CurrentUserId, RequestReason ?? string.Empty, cancellationToken), cancellationToken);

    public async Task<IActionResult> OnPostDecideAftercareAsync(Guid id, Guid requestId, bool approve, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await aftercare.DecideAsync(requestId, CurrentUserId, approve, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostRecordAftercareRefundAsync(Guid id, Guid requestId, string? refundReference, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await aftercare.RecordRefundAsync(requestId, CurrentUserId, refundReference, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostInspectReturnAsync(Guid id, Guid requestId, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await aftercare.InspectReturnAsync(requestId, CurrentUserId, InspectionCondition, Restock, InspectionNotes, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    public async Task<IActionResult> OnPostRecordReturnReceivedAsync(Guid id, Guid requestId, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        try
        {
            await aftercare.RecordReturnReceivedAsync(requestId, CurrentUserId, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    private async Task<IActionResult> RequestAftercareAsync(Guid id, Func<Task<SaleAftercareRequest>> operation, CancellationToken cancellationToken)
    {
        try
        {
            await operation();
            return RedirectToPage(new { id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure || ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            ModelState.AddModelError(string.Empty, "O pedido mudou ou ja existe uma solicitacao em andamento. Atualize a conversa e tente novamente.");
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }
    }

    private async Task<bool> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        var conversation = await conversations.GetAuthorizedAsync(id, CurrentUserId, IsAdmin, cancellationToken);
        if (conversation is null) return false;
        Conversation = conversation;
        Messages = await conversations.GetMessagesAsync(id, CurrentUserId, IsAdmin, cancellationToken);
        Offers = await offers.ListForConversationAsync(id, CurrentUserId, IsAdmin, cancellationToken);
        Sales = await reservations.ListSalesForConversationAsync(id, CurrentUserId, IsAdmin, cancellationToken);
        PaymentsBySale = await payments.ListBySaleIdsAsync(Sales.Select(s => s.Id), cancellationToken);
        AftercareBySale = (await aftercare.ListBySaleIdsAsync(Sales.Select(s => s.Id), cancellationToken))
            .ToDictionary(x => x.Key, x => (IReadOnlyList<SaleAftercareRequest>)x.Value);
        EventsBySale = await completion.ListEventsBySaleIdsAsync(Sales.Select(s => s.Id), cancellationToken);
        WhatsAppLinks = [];
        foreach (var sale in Sales)
        {
            if (reservations.BuildWhatsAppUrlIfConfirmed(sale) is { } url)
                WhatsAppLinks[sale.Id] = url;
        }
        return true;
    }
}
