namespace Wms.Api.Auth;

// Persistence model only. Public IDs need not be UUIDs.
internal sealed record AuthUser(long Id, string PublicId, string Username, string Name,
    bool IsAdmin, bool Active, bool MustChangePassword, string PasswordHash)
{
    public override string ToString() => nameof(AuthUser);
}

internal sealed record CurrentSession(AuthUser User, string TokenHash)
{
    public override string ToString() => nameof(CurrentSession);
}
