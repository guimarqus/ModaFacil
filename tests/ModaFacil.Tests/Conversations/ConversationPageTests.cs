using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Accounts;
using ModaFacil.Catalog;

namespace ModaFacil.Tests.Conversations;

public class ConversationPageTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Anonymous_and_unconfirmed_users_cannot_access_conversations()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var anonymous = await client.GetAsync("/Conversations");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/Account/Login", anonymous.Headers.Location?.ToString());

        var adminPage = await client.GetAsync("/Admin/Conversations");
        Assert.Equal(HttpStatusCode.Redirect, adminPage.StatusCode);
        Assert.Contains("/Account/Login", adminPage.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Verified_customer_starts_conversation_and_admin_views_it()
    {
        using var factory = new TestApplicationFactory();
        using var customerClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Guid productId;

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var customer = new ApplicationUser
            {
                UserName = "ana@example.test", Email = "ana@example.test",
                DisplayName = "Ana", PhoneNumber = "69991112222", EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(customer, "SenhaForte123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(customer, AccountRoles.Customer)).Succeeded);

            var admin = new ApplicationUser
            {
                UserName = "admin@example.test", Email = "admin@example.test",
                DisplayName = "Admin", PhoneNumber = "69993334444", EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(admin, "SenhaForte123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(admin, AccountRoles.Admin)).Succeeded);

            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            var category = await catalog.CreateCategoryAsync("Vestidos", CancellationToken.None);
            var product = await catalog.CreateProductAsync(new CreateProductRequest(
                "Vestido Azul", "Lindo", "Farm", category.Id, ProductCondition.Excelente, 120m, admin.Id),
                CancellationToken.None);
            await catalog.AddVariantAsync(product.Id, "M", "Azul", 2, CancellationToken.None);
            await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
            await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);
            productId = product.Id;
        }

        await LoginAsync(customerClient, "ana@example.test", "SenhaForte123!");
        var listResp = await customerClient.GetAsync("/Conversations");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);

        var startResp = await PostFormAsync(customerClient, $"/Catalog/Details/{productId}", "/Conversations?handler=Start", new()
        {
            ["productId"] = productId.ToString()
        });
        Assert.Equal(HttpStatusCode.Redirect, startResp.StatusCode);
        Assert.Contains("/Conversations/Details/", startResp.Headers.Location?.ToString());
        var detailsHtml = await customerClient.GetStringAsync(startResp.Headers.Location!.ToString());
        Assert.Contains("messageForm", detailsHtml);
        Assert.Contains("/lib/signalr/signalr.min.js", detailsHtml);
        Assert.Contains("/js/chat.js", detailsHtml);

        using var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await LoginAsync(adminClient, "admin@example.test", "SenhaForte123!");
        var adminHtml = await adminClient.GetStringAsync("/Admin/Conversations");
        Assert.Contains("Vestido Azul", adminHtml);
    }

    [Fact]
    public async Task Customer_cannot_read_another_customers_conversation_over_http()
    {
        using var factory = new TestApplicationFactory();
        using var ownerClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var otherClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Guid conversationId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            foreach (var (email, name) in new[] { ("owner@example.test", "Dona"), ("other@example.test", "Outra") })
            {
                var customer = new ApplicationUser { UserName = email, Email = email, DisplayName = name, PhoneNumber = "69991112222", EmailConfirmed = true };
                Assert.True((await users.CreateAsync(customer, "SenhaForte123!")).Succeeded);
                Assert.True((await users.AddToRoleAsync(customer, AccountRoles.Customer)).Succeeded);
            }

            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            var conversations = scope.ServiceProvider.GetRequiredService<ModaFacil.Conversations.ConversationService>();
            var category = await catalog.CreateCategoryAsync("Saias", CancellationToken.None);
            var product = await catalog.CreateProductAsync(new CreateProductRequest(
                "Saia", "Descrição", "Loja", category.Id, ProductCondition.Bom, 50m, "admin"), CancellationToken.None);
            await catalog.AddVariantAsync(product.Id, "M", "Preto", 1, CancellationToken.None);
            await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
            await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);
            conversationId = (await conversations.GetOrCreateAsync(product.Id, (await users.FindByEmailAsync("owner@example.test"))!.Id, CancellationToken.None)).Id;
        }

        await LoginAsync(otherClient, "other@example.test", "SenhaForte123!");
        var response = await otherClient.GetAsync($"/Conversations/Details/{conversationId}");
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location?.ToString());

        var paymentPost = await PostFormAsync(otherClient, "/Conversations", $"/Conversations/Details/{conversationId}?handler=RecordPayment", new()
        {
            ["saleId"] = Guid.NewGuid().ToString(),
            ["amount"] = "50",
            ["channel"] = "1"
        });
        Assert.Equal(HttpStatusCode.Found, paymentPost.StatusCode);
        Assert.Contains("/Account/AccessDenied", paymentPost.Headers.Location?.ToString());
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        var html = await client.GetStringAsync("/Account/Login");
        var token = ExtractToken(html);
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string tokenPageUrl, string postUrl, Dictionary<string, string> fields)
    {
        var html = await client.GetStringAsync(tokenPageUrl);
        fields["__RequestVerificationToken"] = ExtractToken(html);
        return await client.PostAsync(postUrl, new FormUrlEncodedContent(fields));
    }

    private static string ExtractToken(string html)
    {
        var input = Regex.Matches(html, "<input[^>]+>")
            .Select(x => x.Value)
            .First(x => x.Contains("name=\"__RequestVerificationToken\""));
        return Regex.Match(input, "value=\"([^\"]+)\"").Groups[1].Value;
    }
}
