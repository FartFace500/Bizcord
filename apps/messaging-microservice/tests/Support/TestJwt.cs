using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Bizcord.Messaging.Tests.Support;

/// <summary>Builds JWTs with the local Bizcord demo signing key used by Messaging and the local gateway.</summary>
public static class TestJwt
{
    public const string SigningKey = "local-bizcord-demo-key-only-change-before-any-real-deployment-2026";

    public static string Create(params Claim[] claims)
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static string InternalService(string subject = "11111111-1111-1111-1111-111111111111")
        => Create(
            new Claim("sub", subject),
            new Claim("role", "internal-service"));

    public static string Member(string subject = "11111111-1111-1111-1111-111111111111")
        => Create(
            new Claim("sub", subject),
            new Claim("role", "member"));
}
