using Npgsql;
using Wms.Api.Auth.Passwords;
using Wms.Api.Auth.Persistence;

namespace Wms.Api.Auth;

internal sealed class ChangePassword(NpgsqlDataSource source, PasswordWork passwords)
{
    public async Task<AuthResult> ExecuteAsync(CurrentSession session, PasswordRequest input, CancellationToken ct)
    {
        var (currentPassword, newPassword) = input;
        if (newPassword is not { Length: >= 12 and <= 128 })
            return new AuthResult.Rejected(400, "New password must be 12 to 128 characters");
        if (currentPassword == newPassword)
            return new AuthResult.Rejected(400, "New password must be different");
        if (currentPassword is null || !await passwords.VerifyAsync(session.User, currentPassword, ct))
            return new AuthResult.Rejected(400, "Current password is incorrect");

        var hash = await passwords.HashAsync(session.User, newPassword, ct);
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        var current = await AuthRepository.LockUserAsync(tx, session.User.Id, ct);
        if (current is not { Active: true } || current.PasswordHash != session.User.PasswordHash ||
            !await AuthRepository.LockSessionAsync(tx, current.Id, session.TokenHash, ct))
            return AuthResult.Unauthorized;

        var token = SessionToken.Create();
        await AuthRepository.ChangePasswordAsync(tx, current.Id, hash, ct);
        await AuthRepository.IssueAsync(tx, current.Id, SessionToken.Hash(token), ct);
        await tx.CommitAsync(ct);
        return new AuthResult.Issued(current with { PasswordHash = hash, MustChangePassword = false }, token);
    }
}
