using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace ModaFacil.Accounts;

public sealed class CustomerVerifiedRequirement : IAuthorizationRequirement;

public sealed class CustomerVerifiedHandler(UserManager<ApplicationUser> users)
    : AuthorizationHandler<CustomerVerifiedRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, CustomerVerifiedRequirement requirement)
    {
        var user = await users.GetUserAsync(context.User);
        if (user is not null && user.EmailConfirmed && await users.IsInRoleAsync(user, AccountRoles.Customer))
            context.Succeed(requirement);
    }
}
