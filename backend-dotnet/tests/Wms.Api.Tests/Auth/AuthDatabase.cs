using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Wms.Api.Tests.Auth;

// Each case owns one new schema. Nothing in the application initializes tables.
public abstract class AuthDatabase : IAsyncLifetime
{
    protected const string Username = "test.operator";
    protected const string Temporary = "  ชุดทดสอบ🚚-01  ";
    protected const string Replacement = "Updated-test-รหัสผ่าน";
    protected const string OriginalHash = "scrypt$131072$8$1$AAECAwQFBgcICQoLDA0ODw==$" +
        "55x2jApy9jAfOiQvP5UhTVc5NdaPTwRKTI0F9gMiyS5JJNEGBYp/gt1XNUTD1aKKl3scf0BjWTZygnsfAkDRdw==";

    private readonly string _schema = $"auth_test_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program>? _factory;
    private bool _created;

    protected NpgsqlConnection Db { get; private set; } = null!;
    protected HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var secret = Environment.GetEnvironmentVariable("FOUNDATION_DB_PASSWORD");
        Assert.False(string.IsNullOrWhiteSpace(secret), "Load the local foundation test credentials first.");
        Db = new NpgsqlConnection(new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = 55433,
            Database = "apo_foundation_test",
            Username = "foundation",
            Password = secret,
            Pooling = false,
            SearchPath = _schema
        }.ConnectionString);
        await Db.OpenAsync();
        Assert.True(await Db.ExecuteScalarAsync<bool>("""
            SELECT current_database() = 'apo_foundation_test' AND current_user = 'foundation'
               AND current_setting('server_version_num')::integer / 10000 = 18
            """));
        await using (var tx = await Db.BeginTransactionAsync())
        {
            await Db.ExecuteAsync($"CREATE SCHEMA {_schema}", transaction: tx);
            foreach (var file in new[] { "001_module1.sql", "002_project_setup.sql", "003_internal_bigint_ids.sql" })
            {
                var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "migrations", file));
                await Db.ExecuteAsync(sql, transaction: tx);
            }

            await Db.ExecuteAsync("""
                INSERT INTO users (id, public_id, username, name, password_hash) OVERRIDING SYSTEM VALUE
                VALUES (9007199254740993, 'worker-old', @Username, 'Operator', @OriginalHash);
                UPDATE projects SET status = 'draft' WHERE public_id <> 'apo';
                INSERT INTO memberships(user_id, project_id, role_id)
                SELECT u.id, p.id, CASE WHEN p.public_id = 'mdr' THEN 'manager' ELSE 'operator' END
                FROM users u CROSS JOIN projects p;
                """, new { Username, OriginalHash }, tx);
            await tx.CommitAsync();
            _created = true;
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Foundation:Compose", "false");
            builder.UseSetting("Foundation:AuthSchema", _schema);
            builder.UseSetting("FOUNDATION_DB_PASSWORD", secret);
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
            builder.UseSetting("APP_ORIGIN", "http://localhost:4200");
            builder.ConfigureServices(s =>
            {
                s.AddDataProtection().UseEphemeralDataProtectionProvider();
                s.AddSingleton<IStartupFilter, ProtectedProbe>();
            });
        });
        Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        Client.DefaultRequestHeaders.Add("X-WMS-Request", "1");
        Client.DefaultRequestHeaders.Add("Origin", "http://localhost:4200");
    }

    // Exercise the default password gate without adding a test route to the shipped application.
    private sealed class ProtectedProbe : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseEndpoints(routes => routes.MapGet("/test/protected", () => "ok").RequireAuthorization());
        };
    }

    protected Task<HttpResponseMessage> Login(string password = Temporary, string username = Username) =>
        Client.PostAsJsonAsync("/api/auth/login", new { username, password });

    protected Task<HttpResponseMessage> Change(string? cookie, string currentPassword = Temporary,
        string newPassword = Replacement) =>
        Send("/api/auth/password", cookie, new { currentPassword, newPassword });

    protected Task<HttpResponseMessage> Probe(string cookie) => Send("/test/protected", cookie);

    private async Task<HttpResponseMessage> Send(string path, string? cookie, object? body = null)
    {
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path);
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await Client.SendAsync(request);
    }

    protected static string Cookie(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.Created)
    {
        Assert.Equal(status, response.StatusCode);
        var header = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("max-age=28800", header);
        Assert.Contains("httponly", header.ToLowerInvariant());
        Assert.Contains("samesite=lax", header.ToLowerInvariant());
        Assert.Contains("path=/", header);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return header.Split(';')[0];
    }

    protected static async Task Error(HttpResponseMessage response, int status, string message, bool issued = false)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(issued, response.Headers.Contains("Set-Cookie"));
        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, error.EnumerateObject().Count());
        Assert.Equal(status, error.GetProperty("statusCode").GetInt32());
        Assert.Equal(message, error.GetProperty("message").GetString());
    }

    public async Task DisposeAsync()
    {
        try
        {
            Client?.Dispose();
            if (_factory != null) await _factory.DisposeAsync();
        }
        finally
        {
            if (_created) await Db.ExecuteAsync($"DROP SCHEMA {_schema} CASCADE");
            if (Db != null) await Db.DisposeAsync();
        }
    }
}
