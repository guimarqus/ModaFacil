using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Accounts;

namespace ModaFacil.Tests.Accounts;

public class AccountPageTests(TestApplicationFactory factory)
    : IClassFixture<TestApplicationFactory>
{
    [Fact]
    public async Task Registration_page_is_available()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/Account/Register");

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Customer_registers_confirms_email_logs_in_and_logs_out()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var email = "ana@example.test";
        var password = "SenhaForte123!";

        var register = await PostFormAsync(client, "/Account/Register", new()
        {
            ["Input.DisplayName"] = "Ana", ["Input.Email"] = email,
            ["Input.Phone"] = "69999999999", ["Input.Password"] = password,
            ["Input.Role"] = "Admin"
        });
        Assert.Equal(HttpStatusCode.Redirect, register.StatusCode);
        Assert.Single(factory.Email.Sent);
        Assert.DoesNotContain(factory.Email.Sent.Single().Code, await register.Content.ReadAsStringAsync());
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByEmailAsync(email))!;
            Assert.False(await users.IsInRoleAsync(user, AccountRoles.Admin));
        }

        var beforeConfirmation = await PostFormAsync(client, "/Account/Login", new()
        {
            ["Input.Email"] = email, ["Input.Password"] = password
        });
        Assert.Equal(HttpStatusCode.OK, beforeConfirmation.StatusCode);

        var confirmed = await PostFormAsync(client, "/Account/Confirm?email=" + Uri.EscapeDataString(email), new()
        {
            ["Email"] = email, ["Code"] = factory.Email.Sent.Single().Code
        });
        Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);

        var loggedIn = await PostFormAsync(client, "/Account/Login", new()
        {
            ["Input.Email"] = email, ["Input.Password"] = password
        });
        Assert.Equal(HttpStatusCode.Redirect, loggedIn.StatusCode);
        Assert.Contains("Sair", await client.GetStringAsync("/"));

        var loggedOut = await PostFormAsync(client, "/Account/Logout", new());
        Assert.Equal(HttpStatusCode.Redirect, loggedOut.StatusCode);
        Assert.Contains("Entrar", await client.GetStringAsync("/"));
    }

    [Fact]
    public async Task Registration_without_phone_does_not_create_customer()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await PostFormAsync(client, "/Account/Register", new()
        {
            ["Input.DisplayName"] = "Ana", ["Input.Email"] = "ana@example.test",
            ["Input.Phone"] = "", ["Input.Password"] = "SenhaForte123!"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Null(await users.FindByEmailAsync("ana@example.test"));
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, Dictionary<string, string> fields)
    {
        var html = await client.GetStringAsync(path);
        var input = Regex.Matches(html, "<input[^>]+>")
            .Select(x => x.Value)
            .First(x => x.Contains("name=\"__RequestVerificationToken\""));
        var token = Regex.Match(input, "value=\"([^\"]+)\"").Groups[1].Value;
        fields["__RequestVerificationToken"] = token;
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }
}
