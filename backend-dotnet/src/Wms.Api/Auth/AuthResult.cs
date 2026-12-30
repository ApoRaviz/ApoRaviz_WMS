namespace Wms.Api.Auth;

internal abstract record AuthResult
{
    public sealed record Issued(AuthUser User, string Token) : AuthResult
    {
        public override string ToString() => nameof(Issued);
    }

    public sealed record Rejected(int Status, string Message) : AuthResult;

    public static readonly Rejected InvalidLogin = new(401, "Invalid username or password");
    public static readonly Rejected Unauthorized = new(401, "Unauthorized");
}
