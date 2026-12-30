using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Org.BouncyCastle.Crypto.Generators;

namespace Wms.Api.Auth.Passwords;

internal sealed class LegacyPasswordHasher : IPasswordHasher<AuthUser>
{
    // Only accept the profile written by backend/src/security.ts. A stored value cannot increase scrypt's cost.
    private const string Prefix = "scrypt$131072$8$1$";
    private const int SaltBytes = 16;
    private const int KeyBytes = 64;
    private const int SaltChars = 24; // Padded Base64 of 16 bytes.
    private const int KeyChars = 88; // Padded Base64 of 64 bytes.

    public string HashPassword(AuthUser user, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var key = DeriveKey(password, salt);
        try
        {
            return $"{Prefix}{Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public PasswordVerificationResult VerifyHashedPassword(AuthUser user, string hashedPassword, string providedPassword)
    {
        if (hashedPassword.Length != Prefix.Length + SaltChars + 1 + KeyChars ||
            !hashedPassword.StartsWith(Prefix, StringComparison.Ordinal) ||
            hashedPassword[Prefix.Length + SaltChars] != '$')
            return PasswordVerificationResult.Failed;

        var salt = new byte[SaltBytes];
        Span<byte> expected = stackalloc byte[KeyBytes];
        if (!TryDecode(hashedPassword.AsSpan(Prefix.Length, SaltChars), salt) ||
            !TryDecode(hashedPassword.AsSpan(^KeyChars), expected))
            return PasswordVerificationResult.Failed;

        var actual = DeriveKey(providedPassword, salt);
        try
        {
            // SuccessRehashNeeded would let Identity rewrite the hash during login before the transaction.
            return CryptographicOperations.FixedTimeEquals(actual, expected)
                ? PasswordVerificationResult.Success
                : PasswordVerificationResult.Failed;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(actual);
            CryptographicOperations.ZeroMemory(expected);
        }
    }

    private static bool TryDecode(ReadOnlySpan<char> encoded, Span<byte> bytes) =>
        Convert.TryFromBase64Chars(encoded, bytes, out var written) &&
        written == bytes.Length &&
        encoded.SequenceEqual(Convert.ToBase64String(bytes));

    private static byte[] DeriveKey(string password, byte[] salt)
    {
        var bytes = Encoding.UTF8.GetBytes(password);
        try
        {
            return SCrypt.Generate(bytes, salt, 131072, 8, 1, KeyBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
