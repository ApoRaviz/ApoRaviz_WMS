using Microsoft.AspNetCore.Identity;
using Npgsql;
using Wms.Api.Auth.Passwords;
using Wms.Api.Auth.Persistence;

namespace Wms.Api.Auth;

internal sealed class Login(NpgsqlDataSource source, IUserStore<AuthUser> users,
    PasswordWork passwords, LoginThrottle throttle)
{
    public async Task<AuthResult> ExecuteAsync(string ip, LoginRequest input, CancellationToken ct)
    {
        var username = input.Username.Trim().ToLowerInvariant();
        var password = input.Password;
        if (!throttle.TryReserve(ip, username)) return new AuthResult.Rejected(429, "Too many login attempts");
        if (password is null || username.Length == 0 || username.Contains('\0')) return AuthResult.InvalidLogin;

        var user = await users.FindByNameAsync(username, ct);
        if (user is not { Active: true } || !await passwords.VerifyAsync(user, password, ct))
            return AuthResult.InvalidLogin;

        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        var current = await AuthRepository.LockUserAsync(tx, user.Id, ct);
        if (current is not { Active: true } || current.PasswordHash != user.PasswordHash)
            return AuthResult.InvalidLogin;

        var token = SessionToken.Create();
        await AuthRepository.IssueAsync(tx, current.Id, SessionToken.Hash(token), ct);
        await tx.CommitAsync(ct);
        throttle.Clear(ip, username);
        return new AuthResult.Issued(current, token);
    }
}
