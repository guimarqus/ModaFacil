using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Accounts;

namespace ModaFacil.Tests.Accounts;

public class AdminBootstrapTests
{
    [Fact]
    public async Task Bootstrap_creates_one_confirmed_admin_and_refuses_second_run()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using (var emptyRolesScope = factory.Services.CreateScope())
        {
            var roles = emptyRolesScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            await roles.DeleteAsync((await roles.FindByNameAsync(AccountRoles.Admin))!);
            await roles.DeleteAsync((await roles.FindByNameAsync(AccountRoles.Customer))!);
        }
        var password = Guid.NewGuid().ToString("N") + "aA1!";
        Environment.SetEnvironmentVariable("MODAFACIL_BOOTSTRAP_EMAIL", "admin@example.test");
        Environment.SetEnvironmentVariable("MODAFACIL_BOOTSTRAP_PASSWORD", password);
        Environment.SetEnvironmentVariable("MODAFACIL_BOOTSTRAP_PHONE", "69999999999");
        Environment.SetEnvironmentVariable("MODAFACIL_BOOTSTRAP_NAME", "Admin");
        try
        {
            await AdminBootstrap.RunAsync(factory.Services);
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = await users.FindByEmailAsync("admin@example.test");
            Assert.NotNull(admin);
            Assert.True(admin.EmailConfirmed);
            Assert.True(await users.IsInRoleAsync(admin, AccountRoles.Admin));
            await Assert.ThrowsAsync<InvalidOperationException>(() => AdminBootstrap.RunAsync(factory.Services));
        }
        finally
        {
            foreach (var key in new[] { "EMAIL", "PASSWORD", "PHONE", "NAME" })
                Environment.SetEnvironmentVariable("MODAFACIL_BOOTSTRAP_" + key, null);
        }
    }
}
