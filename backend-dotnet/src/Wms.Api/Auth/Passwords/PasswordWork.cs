using Microsoft.AspNetCore.Identity;

namespace Wms.Api.Auth.Passwords;

internal sealed class PasswordWork(UserManager<AuthUser> identity)
{
    // One legacy scrypt operation needs about 128 MiB. Wait outside the database transaction.
    private static readonly SemaphoreSlim Slots = new(2, 2);

    public async Task<bool> VerifyAsync(AuthUser user, string password, CancellationToken ct)
    {
        await Slots.WaitAsync(ct);
        try { return await identity.CheckPasswordAsync(user, password); }
        finally { Slots.Release(); }
    }

    public async Task<string> HashAsync(AuthUser user, string password, CancellationToken ct)
    {
        await Slots.WaitAsync(ct);
        try { return identity.PasswordHasher.HashPassword(user, password); }
        finally { Slots.Release(); }
    }
}
