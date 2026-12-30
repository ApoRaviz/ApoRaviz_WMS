using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Wms.Api.Infrastructure;

namespace Wms.Api.Health;

internal static class HealthModule
{
    private const string LegacyPolicy = "legacy-health";
    private const string ReadyPolicy = "readiness";

    public static void AddHealthModule(this IServiceCollection services, IConfiguration configuration)
    {
        var checks = services.AddHealthChecks();
        if (string.IsNullOrWhiteSpace(configuration["FOUNDATION_DB_PASSWORD"]))
        {
            checks.AddCheck("postgres", () => HealthCheckResult.Unhealthy("Missing database configuration"));
        }
        else
        {
            services.AddSingleton<HealthRepository>();
            checks.AddCheck<PostgresHealthCheck>("postgres", timeout: TimeSpan.FromSeconds(5));
        }

        services.AddRateLimiter(limits =>
        {
            void ConfigureProbe(FixedWindowRateLimiterOptions window)
            {
                window.PermitLimit = configuration.GetValue("Health:RequestLimit", 120);
                window.Window = TimeSpan.FromMinutes(1);
                window.QueueLimit = 0;
            }
            limits.AddFixedWindowLimiter(LegacyPolicy, ConfigureProbe);
            limits.AddFixedWindowLimiter(ReadyPolicy, ConfigureProbe);
            limits.OnRejected = async (rejected, _) =>
            {
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
                    rejected.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(delay.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                await ApiErrors.WriteAsync(rejected.HttpContext, StatusCodes.Status429TooManyRequests,
                    "Too many requests");
            };
        });
    }

    public static void MapHealthModule(this WebApplication app)
    {
        var health = app.MapGroup("/api/health");
        health.WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));
        health.MapHealthChecks("", Probe(legacy: true)).RequireRateLimiting(LegacyPolicy);
        health.MapHealthChecks("/ready", Probe()).RequireRateLimiting(ReadyPolicy);
        health.MapHealthChecks("/live", Probe(live: true));
    }

    private static HealthCheckOptions Probe(bool live = false, bool legacy = false) => new()
    {
        Predicate = _ => !live,
        ResponseWriter = (context, report) =>
        {
            if (report.Status == HealthStatus.Healthy)
                return context.Response.WriteAsJsonAsync(new HealthResponse("ok"), context.RequestAborted);
            if (legacy)
                return ApiErrors.WriteAsync(context, StatusCodes.Status500InternalServerError, "Internal server error");
            return context.Response.WriteAsJsonAsync(new HealthResponse("unavailable"), context.RequestAborted);
        }
    };

    private sealed record HealthResponse(string Status);
}
