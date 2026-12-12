using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace Desic.Testing.Integration.Http;

// issues access tokens the test host accepts (stands in for the external identity provider, so the real token validation is exercised)
public static class TestTokens
{
    public const string Audience = "desic-api-test";
    public const string Issuer = "https://issuer.test/";

    // logins linked to seeded test users (see TestWebApplicationFactory)
    public const string SubjectActiveUser = "active-user"; // TestUsers.User01Active, an administrator
    public const string SubjectDeletedUser = "deleted-user"; // TestUsers.User03DeletedInactive
    public const string SubjectInactiveUser = "inactive-user"; // TestUsers.User02Inactive

    private static readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    // the configuration that makes the api trust these tokens
    public static IReadOnlyDictionary<string, string> Configuration { get; } = new Dictionary<string, string>
    {
        ["Authentication:Schemes:Bearer:ValidAudience"] = Audience,
        ["Authentication:Schemes:Bearer:ValidIssuer"] = Issuer,
        ["Authentication:Schemes:Bearer:SigningKeys:0:Issuer"] = Issuer,
        ["Authentication:Schemes:Bearer:SigningKeys:0:Value"] = Convert.ToBase64String(_key),
    };

    // subject null: the token has no subject claim
    // claims are added to the token as they are, so a bool stays a JSON boolean
    // issuedAt: the "iat" (and "nbf") of the token; without it they are two hours before the expiry, which the api reads as a token issued long ago
    public static string Create(string? subject = SubjectActiveUser, string audience = Audience, string issuer = Issuer, DateTime? expires = null, byte[]? key = null,
        IReadOnlyDictionary<string, object>? claims = null, DateTime? issuedAt = null)
    {
        var expiresOn = expires ?? DateTime.UtcNow.AddHours(1);
        var allClaims = claims == null ? [] : new Dictionary<string, object>(claims);
        if (subject != null) allClaims[JwtRegisteredClaimNames.Sub] = subject;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Audience = audience,
            Claims = allClaims.Count == 0 ? null : allClaims,
            Expires = expiresOn,
            IssuedAt = issuedAt ?? expiresOn.AddHours(-2),
            Issuer = issuer,
            NotBefore = issuedAt ?? expiresOn.AddHours(-2),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key ?? _key), SecurityAlgorithms.HmacSha256),
        });
    }
}
