using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Wms.Api.Auth.Persistence;
using Wms.Api.Infrastructure;

namespace Wms.Api.Auth;

internal sealed class SessionAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "WmsSession";
    public const string CookieName = "wms_session";
    public const string PasswordChanged = "password_changed";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Public endpoints (especially liveness and login) must not depend on the old cookie or database.
        if (Context.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is null ||
            ReadCookie() is not { Length: > 0 and <= 200 } token)
            return AuthenticateResult.NoResult();

        var tokenHash = SessionToken.Hash(token);
        var users = Context.RequestServices.GetRequiredService<AuthRepository>();
        var user = await users.CurrentAsync(tokenHash, Context.RequestAborted);
        if (user is not { Active: true }) return AuthenticateResult.NoResult();

        Context.Features.Set(new CurrentSession(user, tokenHash));
        var identity = new ClaimsIdentity(SchemeName);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.PublicId));
        if (!user.MustChangePassword) identity.AddClaim(new Claim(PasswordChanged, "true"));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    private string? ReadCookie()
    {
        // Match Nest's first exact name, including case, even when two paths set the same cookie.
        foreach (var header in Request.Headers.Cookie)
        {
            if (header is null) continue;
            foreach (var part in header.Split(';', StringSplitOptions.TrimEntries))
            {
                if (part.StartsWith(CookieName + "=", StringComparison.Ordinal))
                    return Uri.UnescapeDataString(part[(CookieName.Length + 1)..]);
            }
        }
        return null;
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        ApiErrors.WriteAsync(Context, StatusCodes.Status401Unauthorized, "Unauthorized");

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        ApiErrors.WriteAsync(Context, StatusCodes.Status403Forbidden, "Password change required");
}
