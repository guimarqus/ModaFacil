using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Accounts;

namespace ModaFacil.Pages.Account;

public sealed class ConfirmModel(EmailVerificationService verification) : PageModel
{
    [BindProperty(SupportsGet = true), Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [BindProperty, Required, RegularExpression("[0-9]{6}")]
    public string Code { get; set; } = "";

    [BindProperty]
    public string? ResendPassword { get; set; }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return Page();
        if (await verification.ConfirmAsync(Email, Code, cancellationToken))
            return RedirectToPage("Login");
        ModelState.AddModelError(string.Empty, "Código inválido ou expirado.");
        return Page();
    }

    public async Task<IActionResult> OnPostResendAsync(CancellationToken cancellationToken)
    {
        if (Email.Length is > 0 and <= 256 && !string.IsNullOrEmpty(ResendPassword))
            await verification.ResendAsync(Email, ResendPassword, cancellationToken);
        return RedirectToPage("Confirm", new { email = Email });
    }
}
