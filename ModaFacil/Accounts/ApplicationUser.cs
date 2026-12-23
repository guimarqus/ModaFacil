using Microsoft.AspNetCore.Identity;

namespace ModaFacil.Accounts;

public sealed class ApplicationUser : IdentityUser
{
    public required string DisplayName { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
