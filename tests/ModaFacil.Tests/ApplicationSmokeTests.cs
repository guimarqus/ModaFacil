using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace ModaFacil.Tests;

public class ApplicationSmokeTests(TestApplicationFactory factory)
    : IClassFixture<TestApplicationFactory>
{
    [Fact]
    public async Task Application_starts_and_serves_openapi()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Sample_weather_endpoint_is_absent()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/weatherforecast");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Compiled_tailwind_css_is_served()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/css/site.css");

        response.EnsureSuccessStatusCode();
        Assert.Contains("text-2xl", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Local_chat_client_assets_are_served()
    {
        using var client = factory.CreateClient();

        var signalR = await client.GetAsync("/lib/signalr/signalr.min.js");
        var chat = await client.GetAsync("/js/chat.js");

        signalR.EnsureSuccessStatusCode();
        chat.EnsureSuccessStatusCode();
        Assert.Contains("JoinConversation", await chat.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Missing_database_configuration_fails_explicitly()
    {
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(
            builder => builder.UseSetting("ConnectionStrings:ModaFacil", ""));

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());

        Assert.Contains("ConnectionStrings:ModaFacil", error.Message);
    }
}
