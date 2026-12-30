using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Wms.Api.Tests;

public sealed class FoundationTests
{
    private const string AllowedOrigin = "http://localhost:4200";

    private static WebApplicationFactory<Program> Start(int requestLimit = 30) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("APP_ORIGIN", AllowedOrigin);
            builder.UseSetting("FOUNDATION_DB_PASSWORD", "");
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
            builder.UseSetting("Health:RequestLimit", requestLimit.ToString());
        });

    [Theory]
    [InlineData("POST", null, "https://elsewhere.invalid", "X-WMS-Request header required")]
    [InlineData("PATCH", "0", AllowedOrigin, "X-WMS-Request header required")]
    [InlineData("DELETE", "1", "null", "Origin not allowed")]
    [InlineData("PUT", "1", "http://localhost:4200.example.com", "Origin not allowed")]
    public async Task RejectsInvalidWritesBeforeRouting(string method, string? marker, string origin, string message)
    {
        await using var host = Start();
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/auth/login");
        if (marker is not null) request.Headers.Add("X-WMS-Request", marker);
        request.Headers.Add("Origin", origin);
        using var result = await client.SendAsync(request);
        await AssertError(result, HttpStatusCode.Forbidden, message);
    }

    [Theory]
    [InlineData("GET", null)]
    [InlineData("HEAD", null)]
    [InlineData("OPTIONS", null)]
    [InlineData("POST", null)]
    [InlineData("POST", AllowedOrigin)]
    public async Task AllowsValidRequestsToReachRouting(string method, string? origin)
    {
        await using var host = Start();
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/unmapped");
        if (method == "POST") request.Headers.Add("X-WMS-Request", "1");
        if (origin != null) request.Headers.Add("Origin", origin);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task LivenessDoesNotDependOnDatabaseAndErrorsDoNotLeakDetails()
    {
        await using var host = Start();
        using var client = host.CreateClient();
        using var ready = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("{\"status\":\"unavailable\"}", await ready.Content.ReadAsStringAsync());
        using var legacy = await client.GetAsync("/api/health");
        await AssertError(legacy, HttpStatusCode.InternalServerError, "Internal server error");
        using var live = await client.GetAsync("/api/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.True(live.Headers.CacheControl?.NoStore);
        Assert.Equal("{\"status\":\"ok\"}", await live.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RateLimitProtectsLegacyDatabaseProbeWithoutBlockingLiveness()
    {
        await using var host = Start(1);
        using var client = host.CreateClient();
        using var first = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.InternalServerError, first.StatusCode);
        using var second = await client.GetAsync("/api/health");
        await AssertError(second, HttpStatusCode.TooManyRequests, "Too many requests");
        Assert.NotNull(second.Headers.RetryAfter);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health/live")).StatusCode);
    }

    [Fact]
    public async Task ValidWriteHeadersDoNotTurnHealthIntoAWriteRoute()
    {
        await using var host = Start();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-WMS-Request", "1");
        using var response = await client.PostAsync("/api/health", null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    private static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string message)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, doc.RootElement.EnumerateObject().Count());
        Assert.Equal((int)status, doc.RootElement.GetProperty("statusCode").GetInt32());
        Assert.Equal(message, doc.RootElement.GetProperty("message").GetString());
    }
}
