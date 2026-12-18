using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Identity;

namespace PharmaTrace.Api.Identity;

internal static class Policies
{
    public const string Admin = "Admin";
    public const string FactoryOperator = "FactoryOperator";

    /// <summary>Everyone who works for a company. Only the Admin does not.</summary>
    public const string CompanyUser = "CompanyUser";

    /// <summary>Also allows a user who still has a temporary password.</summary>
    public const string ChangePassword = "ChangePassword";
}

internal static class Authentication
{
    public const string HubsPath = "/hubs";

    public static IServiceCollection AddApiAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtSettings>((options, jwt) =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = JwtSettings.Issuer,
                    ValidAudience = JwtSettings.Issuer,
                    IssuerSigningKey = jwt.SigningKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Email,
                    RoleClaimType = JwtSettings.RoleClaim,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };

                // A browser cannot send headers with a WebSocket, so SignalR puts the token in the address.
                // Program.cs makes sure that the logs never contain that part of an address.
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (context.Request.Path.StartsWithSegments(HubsPath))
                        {
                            context.Token = context.Request.Query["access_token"];
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        // Safe by default: an endpoint needs a login unless it says AllowAnonymous.
        // A temporary password gives access only to the "change password" endpoint.
        var signedIn = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => !context.User.HasClaim(
                claim => claim.Type == JwtSettings.MustChangePasswordClaim))
            .Build();

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(signedIn)
            .SetFallbackPolicy(signedIn)
            .AddPolicy(Policies.Admin, policy => policy.Combine(signedIn).RequireRole(nameof(Role.Admin)))
            .AddPolicy(Policies.FactoryOperator,
                policy => policy.Combine(signedIn).RequireRole(nameof(Role.FactoryOperator)))
            .AddPolicy(Policies.CompanyUser, policy => policy.Combine(signedIn).RequireRole(
                nameof(Role.FactoryOperator), nameof(Role.DistributorUser), nameof(Role.PharmacyUser)))
            .AddPolicy(Policies.ChangePassword, policy => policy.RequireAuthenticatedUser());

        return services;
    }
}
