using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModaFacil.Accounts;
using ModaFacil.Catalog;

namespace ModaFacil.Tests.Catalog;

public class CatalogPageTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Public_catalog_shows_published_product_hides_draft_and_omits_private_data()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        Guid publishedId;
        Guid draftId;
        Guid publishedImageId;
        Guid draftImageId;

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = new ApplicationUser
            {
                UserName = "admin@example.test", Email = "admin@example.test",
                DisplayName = "Admin", PhoneNumber = "69991112222", EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(admin, "SenhaForte123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(admin, AccountRoles.Admin)).Succeeded);

            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            var category = await catalog.CreateCategoryAsync("Vestidos", CancellationToken.None);

            var pub = await catalog.CreateProductAsync(new CreateProductRequest(
                "Vestido Verde", "Tecido leve", "Farm", category.Id, ProductCondition.Excelente, 140m, admin.Id),
                CancellationToken.None);
            await catalog.AddVariantAsync(pub.Id, "M", "Verde", 1, CancellationToken.None);
            var pubImg = await catalog.UploadImageAsync(pub.Id, "pub.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
            await catalog.SetProductStatusAsync(pub.Id, ProductStatus.Published, CancellationToken.None);
            publishedId = pub.Id;
            publishedImageId = pubImg.Id;

            var draft = await catalog.CreateProductAsync(new CreateProductRequest(
                "Peça Rascunho", "Não visível", "Zara", category.Id, ProductCondition.Bom, 50m, admin.Id),
                CancellationToken.None);
            var draftImg = await catalog.UploadImageAsync(draft.Id, "draft.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
            draftId = draft.Id;
            draftImageId = draftImg.Id;
        }

        var listHtml = await client.GetStringAsync("/Catalog");
        Assert.Contains("Vestido Verde", listHtml);
        Assert.DoesNotContain("Peça Rascunho", listHtml);
        Assert.DoesNotContain("admin@example.test", listHtml);
        Assert.DoesNotContain("69991112222", listHtml);

        var detailHtml = await client.GetStringAsync($"/Catalog/Details/{publishedId}");
        Assert.Contains("Vestido Verde", detailHtml);
        Assert.DoesNotContain("admin@example.test", detailHtml);
        Assert.DoesNotContain("69991112222", detailHtml);

        var draftDetail = await client.GetAsync($"/Catalog/Details/{draftId}");
        Assert.Equal(HttpStatusCode.NotFound, draftDetail.StatusCode);

        var pubImgResp = await client.GetAsync($"/catalog/images/{publishedImageId}");
        Assert.Equal(HttpStatusCode.OK, pubImgResp.StatusCode);
        Assert.Equal("image/png", pubImgResp.Content.Headers.ContentType?.MediaType);

        var draftImgResp = await client.GetAsync($"/catalog/images/{draftImageId}");
        Assert.Equal(HttpStatusCode.NotFound, draftImgResp.StatusCode);
    }

    [Fact]
    public async Task Admin_catalog_pages_require_admin_role()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var anonymous = await client.GetAsync("/Admin/Catalog");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/Account/Login", anonymous.Headers.Location?.ToString());

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var customer = new ApplicationUser
            {
                UserName = "cliente@example.test", Email = "cliente@example.test",
                DisplayName = "Cliente", PhoneNumber = "69993334444", EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(customer, "SenhaForte123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(customer, AccountRoles.Customer)).Succeeded);

            var admin = new ApplicationUser
            {
                UserName = "admin@example.test", Email = "admin@example.test",
                DisplayName = "Admin", PhoneNumber = "69995556666", EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(admin, "SenhaForte123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(admin, AccountRoles.Admin)).Succeeded);
        }

        await LoginAsync(client, "cliente@example.test", "SenhaForte123!");
        var forbidden = await client.GetAsync("/Admin/Catalog");
        Assert.Equal(HttpStatusCode.Redirect, forbidden.StatusCode);
        Assert.Contains("/Account/AccessDenied", forbidden.Headers.Location?.ToString());

        using var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await LoginAsync(adminClient, "admin@example.test", "SenhaForte123!");
        var allowed = await adminClient.GetAsync("/Admin/Catalog");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        var html = await client.GetStringAsync("/Account/Login");
        var input = Regex.Matches(html, "<input[^>]+>")
            .Select(x => x.Value)
            .First(x => x.Contains("name=\"__RequestVerificationToken\""));
        var token = Regex.Match(input, "value=\"([^\"]+)\"").Groups[1].Value;
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }
}
