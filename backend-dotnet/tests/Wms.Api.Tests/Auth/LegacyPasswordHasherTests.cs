using Microsoft.AspNetCore.Identity;
using Wms.Api.Auth;
using Wms.Api.Auth.Passwords;

namespace Wms.Api.Tests.Auth;

public sealed class LegacyPasswordHasherTests
{
    // Synthetic fixture from node:crypto.scryptSync with salt bytes 0..15 and backend/src/security.ts settings.
    private const string Password = "  ชุดทดสอบ🚚-01  ";
    private const string NodeHash = "scrypt$131072$8$1$AAECAwQFBgcICQoLDA0ODw==$" +
        "55x2jApy9jAfOiQvP5UhTVc5NdaPTwRKTI0F9gMiyS5JJNEGBYp/gt1XNUTD1aKKl3scf0BjWTZygnsfAkDRdw==";
    private static readonly AuthUser User = new(1, "first-user", "worker", "Worker", false, true, false, NodeHash);
    private readonly LegacyPasswordHasher _hasher = new();

    [Fact]
    public void AcceptsNodeHashWithoutRequestingAnIdentityRehash()
    {
        Assert.Equal(PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(User, NodeHash, Password));
        Assert.Equal(PasswordVerificationResult.Failed, _hasher.VerifyHashedPassword(User, NodeHash, Password.Trim()));
    }

    [Fact]
    public void WritesTheLegacyFormatWithFreshRandomSalts()
    {
        var first = _hasher.HashPassword(User, Password);
        var second = _hasher.HashPassword(User, Password);
        var fields = first.Split('$');

        Assert.Equal(6, fields.Length);
        Assert.StartsWith("scrypt$131072$8$1$", first, StringComparison.Ordinal);
        Assert.Equal(16, Convert.FromBase64String(fields[4]).Length);
        Assert.Equal(64, Convert.FromBase64String(fields[5]).Length);
        Assert.NotEqual(fields[4], second.Split('$')[4]);
        Assert.Equal(PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(User, first, Password));
    }

    [Fact]
    public void RejectsMalformedValuesAndUntrustedWorkFactors()
    {
        string[] invalid =
        [
            "",
            "unknown",
            NodeHash.Replace("131072", "262144"),
            NodeHash.Replace("$8$1$", "$8$2$"),
            NodeHash.Replace("AAEC", "!!!!"),
            NodeHash.Replace("55x2", "----"),
            NodeHash.Replace("ODw==", "ODx=="),
            NodeHash.Replace("ODw==", "ODwc="),
            NodeHash[..^1],
            NodeHash + "$ignored"
        ];

        foreach (var hash in invalid)
            Assert.Equal(PasswordVerificationResult.Failed, _hasher.VerifyHashedPassword(User, hash, Password));
    }
}
