using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace Wms.Api.Health;

internal sealed class PostgresHealthCheck(HealthRepository repository) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (await repository.CanQueryAsync(cancellationToken))
                return HealthCheckResult.Healthy();
        }
        catch (Exception error) when (error is NpgsqlException or TimeoutException)
        {
            // Keep the failure category useful without logging connection or session information.
            return HealthCheckResult.Unhealthy(error.GetType().Name);
        }
        return HealthCheckResult.Unhealthy("Unexpected database response");
    }
}
