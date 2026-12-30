using System.Net;
using Dapper;
using Wms.Api.Auth;
using Wms.Api.Auth.Passwords;

namespace Wms.Api.Tests.Auth;

[Trait("Category", "Postgres")]
public sealed class AuthTransactionTests : AuthDatabase
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ResetOrDisableWhileRequestWaitsForUserLock(bool changing, bool disable)
    {
        var cookie = changing ? Cookie(await Login()) : null;
        const string temporaryReset = "New-reset-test-123!";
        var resetHash = new LegacyPasswordHasher().HashPassword(
            new AuthUser(1, "test", Username, "Test", false, true, true, OriginalHash), temporaryReset);

        await using var admin = await Db.BeginTransactionAsync();
        await Db.ExecuteAsync("SELECT id FROM users FOR UPDATE", transaction: admin);
        var pending = changing ? Change(cookie) : Login();
        await WaitForBlockedRequest(admin, pending);

        if (disable)
            await Db.ExecuteAsync("UPDATE users SET active = false", transaction: admin);
        else
            await Db.ExecuteAsync("UPDATE users SET password_hash = @resetHash, must_change_password = true",
                new { resetHash }, admin);
        await Db.ExecuteAsync("DELETE FROM sessions", transaction: admin);
        await admin.CommitAsync();

        await Error(await pending, 401, changing ? "Unauthorized" : "Invalid username or password");
        Assert.Equal(0, await Db.ExecuteScalarAsync<int>("SELECT count(*) FROM sessions"));
        await Error(await Login(), 401, "Invalid username or password");
        if (!disable)
        {
            var reset = Cookie(await Login(temporaryReset));
            await Error(await Probe(reset), 403, "Password change required");
        }
    }

    [Fact]
    public async Task SessionThatExpiresWhileWaitingForLockCannotChangePassword()
    {
        var cookie = Cookie(await Login());
        await Db.ExecuteAsync("UPDATE sessions SET expires_at = clock_timestamp() + interval '1.5 seconds'");
        await using var holder = await Db.BeginTransactionAsync();
        await Db.ExecuteAsync("SELECT user_id FROM sessions FOR UPDATE", transaction: holder);
        var pending = Change(cookie);
        await WaitForBlockedRequest(holder, pending);
        await Db.ExecuteAsync("SELECT pg_sleep(greatest(0, extract(epoch FROM expires_at - clock_timestamp()))) FROM sessions",
            transaction: holder);
        await holder.CommitAsync();
        await Error(await pending, 401, "Unauthorized");
        Assert.True(await Db.ExecuteScalarAsync<bool>("SELECT password_hash = @OriginalHash FROM users", new { OriginalHash }));
    }

    // Observe the actual wait, including connections opened after the holder began.
    private async Task WaitForBlockedRequest(Npgsql.NpgsqlTransaction holder, Task<HttpResponseMessage> pending)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!await Db.ExecuteScalarAsync<bool>("""
            SELECT EXISTS (SELECT 1 FROM pg_locks
                WHERE NOT granted AND pg_backend_pid() = ANY(pg_blocking_pids(pid)))
            """, transaction: holder))
        {
            Assert.False(pending.IsCompleted, "Request finished before waiting on the database lock.");
            await Task.Delay(15, timeout.Token);
        }
    }

    [Fact]
    public async Task OnlyOneConcurrentChangeCanReplaceThePassword()
    {
        var first = Cookie(await Login());
        var second = Cookie(await Login());
        var responses = await Task.WhenAll(Change(first), Change(second, newPassword: "Different-test-123!"));
        var winner = Cookie(Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created));
        await Error(Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Unauthorized), 401, "Unauthorized");
        Assert.Equal(1, await Db.ExecuteScalarAsync<int>("SELECT count(*) FROM sessions"));
        Assert.Equal(HttpStatusCode.OK, (await Probe(winner)).StatusCode);
    }

    [Fact]
    public async Task FailedSessionInsertRollsBackPasswordAndRevocationWithoutIssuingCookie()
    {
        var previous = Cookie(await Login());
        await Db.ExecuteAsync("ALTER TABLE sessions ADD CONSTRAINT reject_new CHECK (false) NOT VALID");
        await Error(await Change(previous), 500, "Internal server error");
        await Error(await Login(), 500, "Internal server error");
        Assert.True(await Db.ExecuteScalarAsync<bool>(
            "SELECT password_hash = @OriginalHash AND must_change_password FROM users", new { OriginalHash }));
        Assert.Equal(1, await Db.ExecuteScalarAsync<int>("SELECT count(*) FROM sessions"));
        await Error(await Probe(previous), 403, "Password change required");
    }

    [Fact]
    public async Task ProjectFailureAfterCommitKeepsLoginAndRotatedCookiesUsable()
    {
        await Db.ExecuteAsync("ALTER TABLE projects RENAME TO unavailable_projects");
        using var login = await Login();
        await Error(login, 503, "Project catalog unavailable", issued: true);
        var first = Cookie(login, HttpStatusCode.ServiceUnavailable);
        await Error(await Probe(first), 403, "Password change required");
        using var changed = await Change(first);
        await Error(changed, 503, "Project catalog unavailable", issued: true);
        var rotated = Cookie(changed, HttpStatusCode.ServiceUnavailable);
        await Error(await Probe(first), 401, "Unauthorized");
        Assert.Equal(HttpStatusCode.OK, (await Probe(rotated)).StatusCode);
        await Db.ExecuteAsync("ALTER TABLE unavailable_projects RENAME TO projects");
        Cookie(await Login(Replacement));
    }
}
