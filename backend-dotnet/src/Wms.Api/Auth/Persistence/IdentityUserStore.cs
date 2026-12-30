using Microsoft.AspNetCore.Identity;

namespace Wms.Api.Auth.Persistence;

// Identity reads the existing user rows. Only the locked password use case may write credentials.
internal sealed class IdentityUserStore(AuthRepository users) : IUserPasswordStore<AuthUser>
{
    public Task<AuthUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        users.ByNameAsync(normalizedUserName, cancellationToken);

    public Task<AuthUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        users.ByIdAsync(userId, cancellationToken);

    public Task<string> GetUserIdAsync(AuthUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PublicId);

    public Task<string?> GetUserNameAsync(AuthUser user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Username);

    public Task<string?> GetNormalizedUserNameAsync(AuthUser user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Username.ToUpperInvariant());

    public Task<string?> GetPasswordHashAsync(AuthUser user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.PasswordHash);

    public Task<bool> HasPasswordAsync(AuthUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PasswordHash.Length != 0);

    public Task<IdentityResult> CreateAsync(AuthUser user, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task<IdentityResult> UpdateAsync(AuthUser user, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task<IdentityResult> DeleteAsync(AuthUser user, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task SetPasswordHashAsync(AuthUser user, string? passwordHash, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task SetUserNameAsync(AuthUser user, string? userName, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task SetNormalizedUserNameAsync(AuthUser user, string? normalizedName, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public void Dispose() { }
}
