using Dapper;
using Npgsql;

namespace Wms.Api.Auth.Persistence;

// This is the session's project list. A listed draft does not grant workspace access.
internal sealed class SessionProjects(NpgsqlDataSource source, ILogger<SessionProjects> logger)
{
    private const string Admin = """
        SELECT public_id AS Id, code, name, client, description, accent, status,
               'administrator'::text AS RoleId, 'Administrator'::text AS RoleName,
               ARRAY['workspace.view']::text[] AS Permissions
        FROM projects ORDER BY name
        """;

    private const string Member = """
        SELECT p.public_id AS Id, p.code, p.name, p.client, p.description, p.accent, p.status,
               m.role_id AS RoleId, r.name AS RoleName,
               coalesce(array_agg(rp.permission_id) FILTER (WHERE rp.permission_id IS NOT NULL), '{}') AS Permissions
        FROM projects p JOIN memberships m ON m.project_id = p.id
        JOIN roles r ON r.id = m.role_id
        LEFT JOIN role_permissions rp ON rp.role_id = m.role_id
        WHERE m.user_id = @id AND (p.status = 'active' OR m.role_id = 'manager')
        GROUP BY p.id, m.role_id, r.name ORDER BY p.name
        """;

    public async Task<IEnumerable<AccessibleProject>?> TryListAsync(AuthUser user, CancellationToken ct)
    {
        try
        {
            await using var db = await source.OpenConnectionAsync(ct);
            return await db.QueryAsync<AccessibleProject>(new CommandDefinition(
                user.IsAdmin ? Admin : Member, new { user.Id }, cancellationToken: ct));
        }
        catch (NpgsqlException error) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Session project list unavailable after commit. SQLSTATE {SqlState}", error.SqlState);
            return null;
        }
    }
}
