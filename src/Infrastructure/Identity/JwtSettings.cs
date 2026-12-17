using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace PharmaTrace.Infrastructure.Identity;

/// <summary>The API checks access tokens with the same settings that create them.</summary>
public sealed class JwtSettings
{
    public const string Issuer = "pharmatrace";
    public const string RoleClaim = "role";
    public const string CompanyClaim = "company";
    public const string MustChangePasswordClaim = "must_change_password";
    private const int MinimumKeyBytes = 32;

    public JwtSettings(IConfiguration configuration)
    {
        var key = Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"] ?? string.Empty);
        if (key.Length < MinimumKeyBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:SigningKey needs at least {MinimumKeyBytes} characters. See src/Api/appsettings.Development.example.json.");
        }

        SigningKey = new SymmetricSecurityKey(key);
    }

    public SymmetricSecurityKey SigningKey { get; }
}
