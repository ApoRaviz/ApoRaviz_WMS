using Dapper;
using Npgsql;

namespace Wms.Api.Health;

internal sealed class HealthRepository(NpgsqlDataSource database)
{
    public async Task<bool> CanQueryAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var query = new CommandDefinition("SELECT 1", cancellationToken: cancellationToken);
        return await connection.QuerySingleAsync<int>(query) == 1;
    }
}
