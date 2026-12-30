using Dapper;
using Npgsql;

namespace Wms.Api.Auth.Persistence;

internal sealed class AuthRepository(NpgsqlDataSource source)
{
    private const string UserColumns = """
        SELECT u.id, u.public_id AS PublicId, u.username, u.name, u.is_admin AS IsAdmin,
               u.active, u.must_change_password AS MustChangePassword, u.password_hash AS PasswordHash
        FROM users u
        """;

    public async Task<AuthUser?> ByNameAsync(string username, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        return await db.QuerySingleOrDefaultAsync<AuthUser>(new CommandDefinition(
            UserColumns + " WHERE lower(u.username) = lower(@username)", new { username }, cancellationToken: ct));
    }

    public async Task<AuthUser?> ByIdAsync(string publicId, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        return await db.QuerySingleOrDefaultAsync<AuthUser>(new CommandDefinition(
            UserColumns + " WHERE u.public_id = @publicId", new { publicId }, cancellationToken: ct));
    }

    public async Task<AuthUser?> CurrentAsync(string tokenHash, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        return await db.QuerySingleOrDefaultAsync<AuthUser>(new CommandDefinition(
            UserColumns + " JOIN sessions s ON s.user_id = u.id WHERE s.token_hash = @tokenHash AND s.expires_at > now()",
            new { tokenHash }, cancellationToken: ct));
    }

    public static Task<AuthUser?> LockUserAsync(NpgsqlTransaction tx, long id, CancellationToken ct) =>
        tx.Connection!.QuerySingleOrDefaultAsync<AuthUser>(new CommandDefinition(
            UserColumns + " WHERE u.id = @id FOR UPDATE", new { id }, tx, cancellationToken: ct));

    // Lock in the same order as a reset (user before session). Check expiry after waiting.
    public static Task<bool> LockSessionAsync(NpgsqlTransaction tx, long id, string tokenHash, CancellationToken ct) =>
        tx.Connection!.QuerySingleOrDefaultAsync<bool>(new CommandDefinition("""
            WITH locked AS MATERIALIZED (
                SELECT expires_at FROM sessions WHERE user_id = @id AND token_hash = @tokenHash FOR UPDATE
            )
            SELECT expires_at > clock_timestamp() FROM locked
            """, new { id, tokenHash }, tx, cancellationToken: ct));

    public static async Task ChangePasswordAsync(NpgsqlTransaction tx, long id, string hash, CancellationToken ct)
    {
        await tx.Connection!.ExecuteAsync(new CommandDefinition("""
            UPDATE users SET password_hash = @hash, must_change_password = false WHERE id = @id
            """, new { id, hash }, tx, cancellationToken: ct));
        await tx.Connection!.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sessions WHERE user_id = @id", new { id }, tx, cancellationToken: ct));
    }

    public static Task IssueAsync(NpgsqlTransaction tx, long id, string tokenHash, CancellationToken ct) =>
        tx.Connection!.ExecuteAsync(new CommandDefinition("""
            INSERT INTO sessions (token_hash, user_id, expires_at)
            VALUES (@tokenHash, @id, clock_timestamp() + @lifetime)
            """, new { tokenHash, id, lifetime = SessionToken.Lifetime }, tx, cancellationToken: ct));
}
