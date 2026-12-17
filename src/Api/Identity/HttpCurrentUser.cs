using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Identity;

namespace PharmaTrace.Api.Identity;

/// <summary>Reads the user from the signed access token, never from the request body or the address.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    private ClaimsPrincipal? User => http.HttpContext?.User;

    public Guid? Id => ReadGuid(JwtRegisteredClaimNames.Sub);

    public Guid? CompanyId => ReadGuid(JwtSettings.CompanyClaim);

    public bool IsAdmin => User?.IsInRole(nameof(Role.Admin)) ?? false;

    private Guid? ReadGuid(string claim) => Guid.TryParse(User?.FindFirstValue(claim), out var value) ? value : null;
}
