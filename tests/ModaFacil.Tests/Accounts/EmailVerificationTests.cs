using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Accounts;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Tests.Accounts;

public class EmailVerificationTests
{
    private const string Password = "SenhaForte123!";

    [Fact]
    public async Task Registration_requires_phone_and_creates_unconfirmed_customer()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var result = await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        var user = await users.FindByEmailAsync("ana@example.test");

        Assert.True(result.Succeeded);
        Assert.NotNull(user);
        Assert.Equal("69999999999", user.PhoneNumber);
        Assert.False(user.EmailConfirmed);
        Assert.True(await users.IsInRoleAsync(user, AccountRoles.Customer));
        Assert.False(await users.IsInRoleAsync(user, AccountRoles.Admin));
        Assert.Matches("^[0-9]{6}$", factory.Email.Sent.Single().Code);
    }

    [Fact]
    public async Task Code_expires_after_ten_minutes()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        var code = factory.Email.Sent.Single().Code;

        factory.Clock.Advance(TimeSpan.FromMinutes(10));

        Assert.False(await verification.ConfirmAsync("ana@example.test", code, CancellationToken.None));
    }

    [Fact]
    public async Task Code_is_single_use_and_verified_customer_passes_policy()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        var user = (await users.FindByEmailAsync("ana@example.test"))!;
        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);
        Assert.False((await authorization.AuthorizeAsync(principal, "CustomerVerified")).Succeeded);

        var code = factory.Email.Sent.Single().Code;
        Assert.True(await verification.ConfirmAsync("ana@example.test", code, CancellationToken.None));
        Assert.False(await verification.ConfirmAsync("ana@example.test", code, CancellationToken.None));
        Assert.True((await authorization.AuthorizeAsync(principal, "CustomerVerified")).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(principal, "AdminOnly")).Succeeded);
    }

    [Fact]
    public async Task Five_wrong_attempts_block_the_correct_code()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        var code = factory.Email.Sent.Single().Code;
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < 5; i++)
            Assert.False(await verification.ConfirmAsync("ana@example.test", wrong, CancellationToken.None));

        Assert.False(await verification.ConfirmAsync("ana@example.test", code, CancellationToken.None));
    }

    [Fact]
    public async Task Resend_waits_sixty_seconds_and_replaces_old_code()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        var oldCode = factory.Email.Sent.Single().Code;

        await verification.ResendAsync("ana@example.test", Password, CancellationToken.None);
        Assert.Single(factory.Email.Sent);
        factory.Clock.Advance(TimeSpan.FromSeconds(60));
        await verification.ResendAsync("ana@example.test", Password, CancellationToken.None);

        Assert.Equal(2, factory.Email.Sent.Count);
        Assert.False(await verification.ConfirmAsync("ana@example.test", oldCode, CancellationToken.None));
        Assert.True(await verification.ConfirmAsync("ana@example.test", factory.Email.Sent.Last().Code, CancellationToken.None));
    }

    [Fact]
    public async Task Admin_policy_requires_admin_role()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var admin = new ApplicationUser
        {
            UserName = "admin@example.test", Email = "admin@example.test",
            DisplayName = "Admin", PhoneNumber = "69999999999", EmailConfirmed = true
        };
        Assert.True((await users.CreateAsync(admin, Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(admin, AccountRoles.Admin)).Succeeded);
        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(admin);

        Assert.True((await authorization.AuthorizeAsync(principal, "AdminOnly")).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(principal, "CustomerVerified")).Succeeded);
    }

    [Fact]
    public async Task Existing_and_new_email_return_same_password_validation_errors()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);

        var existing = await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", "aaaaaaaaaaaa", CancellationToken.None);
        var unknown = await verification.RegisterAsync("Bia", "bia@example.test", "69999999999", "aaaaaaaaaaaa", CancellationToken.None);

        Assert.False(existing.Succeeded);
        Assert.Equal(unknown.Errors.Select(x => x.Code), existing.Errors.Select(x => x.Code));
    }

    [Fact]
    public async Task Resend_requires_account_password_before_replacing_code()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        factory.Clock.Advance(TimeSpan.FromSeconds(60));

        await verification.ResendAsync("ana@example.test", "SenhaErrada123!", CancellationToken.None);
        Assert.Single(factory.Email.Sent);
        await verification.ResendAsync("ana@example.test", Password, CancellationToken.None);
        Assert.Equal(2, factory.Email.Sent.Count);
    }

    [Fact]
    public async Task Failed_delivery_can_be_retried_without_orphaning_account()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        factory.Email.FailNext = true;

        var first = await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        var retry = await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);

        Assert.True(first.Succeeded);
        Assert.True(retry.Succeeded);
        Assert.Single(factory.Email.Sent);
    }

    [Fact]
    public async Task Resend_recovers_an_unconfirmed_account_without_a_code_row()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var verification = scope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        await verification.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();
        db.EmailVerificationCodes.Remove(await db.EmailVerificationCodes.SingleAsync());
        await db.SaveChangesAsync();

        await verification.ResendAsync("ana@example.test", Password, CancellationToken.None);

        Assert.Equal(2, factory.Email.Sent.Count);
        Assert.True(await verification.ConfirmAsync("ana@example.test", factory.Email.Sent.Last().Code, CancellationToken.None));
    }

    [Fact]
    public async Task Stale_concurrent_resend_keeps_the_newer_code_and_does_not_throw()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var firstScope = factory.Services.CreateScope();
        using var secondScope = factory.Services.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        var second = secondScope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        await first.RegisterAsync("Ana", "ana@example.test", "69999999999", Password, CancellationToken.None);
        await secondScope.ServiceProvider.GetRequiredService<ModaFacilDbContext>()
            .EmailVerificationCodes.SingleAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(60));

        await first.ResendAsync("ana@example.test", Password, CancellationToken.None);
        await second.ResendAsync("ana@example.test", Password, CancellationToken.None);

        Assert.Equal(2, factory.Email.Sent.Count);
        using var verifyScope = factory.Services.CreateScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<EmailVerificationService>();
        Assert.True(await verify.ConfirmAsync("ana@example.test", factory.Email.Sent.Last().Code, CancellationToken.None));
    }
}
