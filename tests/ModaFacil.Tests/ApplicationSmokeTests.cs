using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;

namespace ModaFacil.Tests;

public class ApplicationSmokeTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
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
}
