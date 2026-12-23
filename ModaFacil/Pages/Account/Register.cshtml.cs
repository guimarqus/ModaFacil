using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Accounts;

namespace ModaFacil.Pages.Account;

public sealed class RegisterModel(EmailVerificationService verification) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return Page();
        var result = await verification.RegisterAsync(
            Input.DisplayName, Input.Email, Input.Phone, Input.Password, cancellationToken);
        if (result.Succeeded)
            return RedirectToPage("Confirm", new { email = Input.Email });

        foreach (var error in result.Errors)
            ModelState.AddModelError(string.Empty, error.Description);
        return Page();
    }

    public sealed class InputModel
    {
        [Required, StringLength(120)] public string DisplayName { get; set; } = "";
        [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
        [Required, StringLength(32)] public string Phone { get; set; } = "";
        [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)] public string Password { get; set; } = "";
    }
}
