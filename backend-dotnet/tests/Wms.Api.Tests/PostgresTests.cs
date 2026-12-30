using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Wms.Api.Tests;

public sealed class PostgresTests
{
    [Fact]
    [Trait("Category", "Postgres")]
    public async Task ReadinessAndLegacyHealthUseIsolatedPostgres()
    {
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FOUNDATION_DB_PASSWORD")),
            "Start the isolated PostgreSQL instance and load .local/foundation.env first.");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Foundation:Compose", "false");
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
        });
        using var client = factory.CreateClient();
        foreach (var path in new[] { "/api/health", "/api/health/ready" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("{\"status\":\"ok\"}", await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [Fact]
    [Trait("Category", "Postgres")]
    public async Task FailedConnectionDoesNotReturnDatabaseDetails()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Foundation:Compose", "false");
            builder.UseSetting("FOUNDATION_DB_PASSWORD", Guid.NewGuid().ToString("N"));
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
        });
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("{\"status\":\"unavailable\"}", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health/live")).StatusCode);
    }
}
