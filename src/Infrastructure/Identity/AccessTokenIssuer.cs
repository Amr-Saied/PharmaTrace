using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Infrastructure.Identity;

internal sealed class AccessTokenIssuer(JwtSettings settings, TimeProvider time) : IAccessTokenIssuer
{
    // Short, because an access token cannot be cancelled.
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public AccessToken Issue(User user)
    {
        var now = time.GetUtcNow();
        var expiresAt = now + Lifetime;

        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
            [JwtRegisteredClaimNames.Email] = user.Email,
            [JwtSettings.RoleClaim] = user.Role.ToString(),
        };

        if (user.CompanyId is { } companyId)
        {
            claims[JwtSettings.CompanyClaim] = companyId.ToString();
        }

        if (user.MustChangePassword)
        {
            claims[JwtSettings.MustChangePasswordClaim] = true;
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtSettings.Issuer,
            Audience = JwtSettings.Issuer,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(settings.SigningKey, SecurityAlgorithms.HmacSha256),
            Claims = claims,
        });

        return new AccessToken(token, expiresAt);
    }
}
