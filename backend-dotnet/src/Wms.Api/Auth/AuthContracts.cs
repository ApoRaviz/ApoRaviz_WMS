using System.Text.Json;

namespace Wms.Api.Auth;

// Nest treats non-string fields as missing. JSON property names are case sensitive.
internal sealed record LoginRequest(string Username, string? Password)
{
    public static LoginRequest Parse(JsonElement? body) =>
        new(AuthFields.Text(body, "username") ?? "", AuthFields.Text(body, "password"));

    public override string ToString() => nameof(LoginRequest);
}

internal sealed record PasswordRequest(string? CurrentPassword, string? NewPassword)
{
    public static PasswordRequest Parse(JsonElement? body) =>
        new(AuthFields.Text(body, "currentPassword"), AuthFields.Text(body, "newPassword"));

    public override string ToString() => nameof(PasswordRequest);
}

internal static class AuthFields
{
    public static string? Text(JsonElement? body, string name)
    {
        if (body is not { ValueKind: JsonValueKind.Object } obj ||
            !obj.TryGetProperty(name, out var field) || field.ValueKind != JsonValueKind.String)
            return null;
        try { return field.GetString(); }
        catch (InvalidOperationException) { return null; } // Invalid Unicode escape.
    }
}

internal sealed record PublicUser(string Id, string Username, string Name, bool IsAdmin, bool Active, bool MustChangePassword)
{
    public static PublicUser From(AuthUser user) =>
        new(user.PublicId, user.Username, user.Name, user.IsAdmin, user.Active, user.MustChangePassword);
}

// Npgsql reports text[] as System.Array in result metadata. Bind typed properties, not constructor arguments.
internal sealed class AccessibleProject
{
    public required string Id { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required string Client { get; init; }
    public required string Description { get; init; }
    public required string Accent { get; init; }
    public required string Status { get; init; }
    public required string RoleId { get; init; }
    public required string RoleName { get; init; }
    public required string[] Permissions { get; init; }
}

internal sealed record SessionResponse(PublicUser User, IEnumerable<AccessibleProject> Projects);
