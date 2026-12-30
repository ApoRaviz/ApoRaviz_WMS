using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Wms.Api.Auth;

namespace Wms.Api.Tests.Auth;

[Trait("Category", "Postgres")]
public sealed class AuthContractTests : AuthDatabase
{
    [Fact]
    public async Task LoginReturnsPublicFieldsAndChecksProjectScopeAndPasswordGate()
    {
        using var response = await Login(username: "  TEST.OPERATOR  ");
        var cookie = Cookie(response);
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, session.EnumerateObject().Count());
        var user = session.GetProperty("user");
        Assert.Equal(6, user.EnumerateObject().Count());
        Assert.Equal("worker-old", user.GetProperty("id").GetString());
        Assert.True(user.GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal(Username, user.GetProperty("username").GetString());
        var projects = session.GetProperty("projects");
        Assert.Equal(2, projects.GetArrayLength());
        Assert.Equal("apo", projects[0].GetProperty("id").GetString());
        Assert.Equal("operator", projects[0].GetProperty("roleId").GetString());
        Assert.Equal("workspace.view", projects[0].GetProperty("permissions")[0].GetString());
        Assert.Equal("mdr", projects[1].GetProperty("id").GetString());
        Assert.Equal("draft", projects[1].GetProperty("status").GetString());
        Assert.Equal("manager", projects[1].GetProperty("roleId").GetString());
        Assert.True(await Db.ExecuteScalarAsync<bool>("""
            SELECT token_hash = @hash AND expires_at - created_at BETWEEN interval '8 hours' AND interval '8 hours 10 seconds'
            FROM sessions WHERE user_id = 9007199254740993
            """, new { hash = SessionToken.Hash(cookie.Split('=')[1]) }));
        Assert.True(await Db.ExecuteScalarAsync<bool>("SELECT password_hash = @OriginalHash FROM users", new { OriginalHash }));
        await Error(await Probe(cookie), 403, "Password change required");

        await Db.ExecuteAsync("UPDATE users SET is_admin = true");
        var admin = await (await Login()).Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(3, admin!.Projects.Count());
        Assert.All(admin.Projects, p => Assert.Equal("administrator", p.RoleId));
    }

    [Fact]
    public async Task ChangeRotatesAllSessionsAndAcceptsTheNewPassword()
    {
        var first = Cookie(await Login());
        var second = Cookie(await Login());
        using var changed = await Change(first);
        var rotated = Cookie(changed);
        var session = await changed.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.False(session!.User.MustChangePassword);
        Assert.Equal(1, await Db.ExecuteScalarAsync<int>("SELECT count(*) FROM sessions"));
        await Error(await Probe(first), 401, "Unauthorized");
        await Error(await Probe(second), 401, "Unauthorized");
        Assert.Equal(HttpStatusCode.OK, (await Probe(rotated)).StatusCode);
        await Error(await Login(), 401, "Invalid username or password");
        Cookie(await Login(Replacement));
    }

    [Fact]
    public async Task RejectsInvalidFieldsInactiveAccountsAndExpiredSessions()
    {
        await Error(await Change(null), 401, "Unauthorized");
        await Error(await Client.PostAsync("/api/auth/login", null), 401, "Invalid username or password");
        await Error(await Client.PostAsJsonAsync("/api/auth/login", Array.Empty<string>()), 401, "Invalid username or password");
        await Error(await Change("wms_session=missing"), 401, "Unauthorized");
        await Error(await Client.PostAsJsonAsync("/api/auth/login",
                new Dictionary<string, string> { ["USERNAME"] = Username, ["PASSWORD"] = Temporary }),
            401, "Invalid username or password");
        await Error(await Client.PostAsJsonAsync("/api/auth/login", new { username = Username, password = 3 }),
            401, "Invalid username or password");
        var cookie = Cookie(await Login());
        await Error(await Change(cookie.Replace("wms_session=", "WMS_SESSION=")), 401, "Unauthorized");
        await Error(await Change("wms_session=missing; " + cookie), 401, "Unauthorized");
        await Error(await Probe(cookie + "; wms_session=missing"), 403, "Password change required");
        await Error(await Change(cookie, newPassword: new string('x', 11)), 400, "New password must be 12 to 128 characters");
        await Error(await Change(cookie, newPassword: new string('x', 129)), 400, "New password must be 12 to 128 characters");
        await Error(await Change(cookie, newPassword: Temporary), 400, "New password must be different");
        await Error(await Change(cookie, currentPassword: "bad"), 400, "Current password is incorrect");
        await Db.ExecuteAsync("UPDATE sessions SET expires_at = now()");
        await Error(await Change(cookie), 401, "Unauthorized");
        await Db.ExecuteAsync("UPDATE sessions SET expires_at = now() + interval '1 hour'; UPDATE users SET active = false");
        await Error(await Change(cookie), 401, "Unauthorized");
        await Error(await Login(), 401, "Invalid username or password");
    }

    [Fact]
    public async Task FiveParallelFailuresConsumeTheLimitEvenForTheCorrectPassword()
    {
        var attempts = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Login("wrong")));
        Assert.Equal(5, attempts.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
        await Error(Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.TooManyRequests), 429, "Too many login attempts");
        await Error(await Login(username: " TEST.Operator "), 429, "Too many login attempts");
        await Error(await Login(username: "someone.else"), 401, "Invalid username or password");
        Assert.Equal(0, await Db.ExecuteScalarAsync<int>("SELECT count(*) FROM sessions"));
    }
}
