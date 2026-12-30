using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Wms.Api.Auth.Passwords;
using Wms.Api.Auth.Persistence;

namespace Wms.Api.Auth;

internal static class AuthModule
{
    private const string PasswordChange = "ChangeOwnPassword";

    public static void AddAuthModule(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<LoginThrottle>();
        services.AddSingleton<AuthRepository>();
        services.AddSingleton<SessionProjects>();
        services.AddIdentityCore<AuthUser>().AddUserStore<IdentityUserStore>();
        services.AddScoped<IPasswordHasher<AuthUser>, LegacyPasswordHasher>();
        services.AddScoped<PasswordWork>();
        services.AddScoped<Login>();
        services.AddScoped<ChangePassword>();

        services.AddAuthentication(SessionAuthentication.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>(SessionAuthentication.SchemeName, _ => { });
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().RequireClaim(SessionAuthentication.PasswordChanged, "true").Build())
            .AddPolicy(PasswordChange, policy => policy.RequireAuthenticatedUser());
    }

    public static void MapAuthModule(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapPost("/login", AuthEndpoints.LoginAsync);
        auth.MapPost("/password", AuthEndpoints.PasswordAsync).RequireAuthorization(PasswordChange);
    }
}
