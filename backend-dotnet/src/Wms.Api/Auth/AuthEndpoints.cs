using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Wms.Api.Auth.Persistence;
using Wms.Api.Infrastructure;

namespace Wms.Api.Auth;

internal static class AuthEndpoints
{
    public static async Task<Results<Created<SessionResponse>, JsonHttpResult<ErrorResponse>>> LoginAsync(
        HttpContext context, JsonElement? body, Login login, SessionProjects projects, IWebHostEnvironment environment,
        CancellationToken ct)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var result = await login.ExecuteAsync(ip, LoginRequest.Parse(body), ct);
        return await RespondAsync(context, result, projects, environment, ct);
    }

    public static async Task<Results<Created<SessionResponse>, JsonHttpResult<ErrorResponse>>> PasswordAsync(
        HttpContext context, JsonElement? body, ChangePassword change, SessionProjects projects,
        IWebHostEnvironment environment, CancellationToken ct)
    {
        var session = context.Features.GetRequiredFeature<CurrentSession>();
        var result = await change.ExecuteAsync(session, PasswordRequest.Parse(body), ct);
        return await RespondAsync(context, result, projects, environment, ct);
    }

    private static async Task<Results<Created<SessionResponse>, JsonHttpResult<ErrorResponse>>> RespondAsync(
        HttpContext context, AuthResult result, SessionProjects projects, IWebHostEnvironment environment,
        CancellationToken ct)
    {
        var response = context.Response;
        response.Headers.CacheControl = "no-store";
        if (result is AuthResult.Rejected error)
            return TypedResults.Json(new ErrorResponse(error.Status, error.Message), statusCode: error.Status);

        // The transaction is committed. Even a later error handler clearing headers must deliver this cookie.
        var issued = (AuthResult.Issued)result;
        response.OnStarting(() =>
        {
            response.Cookies.Append(SessionAuthentication.CookieName, issued.Token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = environment.IsProduction(),
                Path = "/",
                MaxAge = SessionToken.Lifetime,
                Expires = DateTimeOffset.UtcNow.Add(SessionToken.Lifetime)
            });
            return Task.CompletedTask;
        });

        var accessible = await projects.TryListAsync(issued.User, ct);
        if (accessible is null)
            return TypedResults.Json(new ErrorResponse(503, "Project catalog unavailable"), statusCode: 503);
        return TypedResults.Created((string?)null, new SessionResponse(PublicUser.From(issued.User), accessible));
    }
}
