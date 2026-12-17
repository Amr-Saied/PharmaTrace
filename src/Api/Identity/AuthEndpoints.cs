using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.IdentityModel.JsonWebTokens;
using PharmaTrace.Api.Validation;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Identity;

namespace PharmaTrace.Api.Identity;

internal sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, SignedInUserDto User);

internal sealed record CurrentUserDto(string Email, Role Role);

internal static class AuthEndpoints
{
    private const string RefreshCookie = "pt_refresh";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Identity");

        auth.MapPost("/login", LoginAsync).AddEndpointFilter<ValidationFilter<LoginRequest>>().AllowAnonymous();
        auth.MapPost("/refresh", RefreshAsync).AllowAnonymous();
        auth.MapPost("/logout", LogoutAsync).AllowAnonymous();
        auth.MapPost("/change-password", ChangePasswordAsync)
            .AddEndpointFilter<ValidationFilter<ChangePasswordRequest>>()
            .RequireAuthorization(Policies.ChangePassword);
        auth.MapGet("/me", Me);
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, AuthService auth, HttpContext http, CancellationToken cancellationToken)
    {
        var result = await auth.LoginAsync(request, cancellationToken);

        return result switch
        {
            { Session: { } session } => SignedIn(session, http),
            { Status: LoginStatus.NotActive } => TypedResults.Problem("Ask your Admin to activate it.",
                title: "This account is not active", statusCode: StatusCodes.Status403Forbidden),
            _ => TypedResults.Problem("Check the email and the password, then try again.",
                title: "Email or password is wrong", statusCode: StatusCodes.Status401Unauthorized),
        };
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> ChangePasswordAsync(
        ChangePasswordRequest request, AuthService auth, ICurrentUser user, HttpContext http,
        CancellationToken cancellationToken)
    {
        var session = await auth.ChangePasswordAsync(user.Id!.Value, request, cancellationToken);

        // Not 401: the login is fine, only the typed password is wrong.
        return session is null
            ? TypedResults.Problem("Type your current password again.",
                title: "The current password is wrong", statusCode: StatusCodes.Status409Conflict)
            : SignedIn(session, http);
    }

    /// <summary>204 means this browser has no login to continue.</summary>
    private static async Task<Results<Ok<LoginResponse>, NoContent, ProblemHttpResult>> RefreshAsync(
        AuthService auth, HttpContext http, CancellationToken cancellationToken)
    {
        if (!http.Request.Cookies.TryGetValue(RefreshCookie, out var token))
        {
            return TypedResults.NoContent();
        }

        var session = await auth.RefreshAsync(token, cancellationToken);
        if (session is not null)
        {
            return SignedIn(session, http);
        }

        DeleteCookie(http);
        return TypedResults.Problem("Please sign in again.",
            title: "Your login has ended", statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<NoContent> LogoutAsync(
        AuthService auth, HttpContext http, CancellationToken cancellationToken)
    {
        if (http.Request.Cookies.TryGetValue(RefreshCookie, out var token))
        {
            await auth.LogoutAsync(token, cancellationToken);
        }

        DeleteCookie(http);
        return TypedResults.NoContent();
    }

    private static Ok<CurrentUserDto> Me(ClaimsPrincipal user) => TypedResults.Ok(new CurrentUserDto(
        user.FindFirstValue(JwtRegisteredClaimNames.Email)!,
        Enum.Parse<Role>(user.FindFirstValue(JwtSettings.RoleClaim)!)));

    private static Ok<LoginResponse> SignedIn(AuthSession session, HttpContext http)
    {
        var cookie = CookieOptions(http);
        cookie.Expires = session.RefreshToken.ExpiresAt;
        http.Response.Cookies.Append(RefreshCookie, session.RefreshToken.Value, cookie);

        return TypedResults.Ok(
            new LoginResponse(session.AccessToken.Value, session.AccessToken.ExpiresAt, session.User));
    }

    private static void DeleteCookie(HttpContext http) =>
        http.Response.Cookies.Delete(RefreshCookie, CookieOptions(http));

    private static CookieOptions CookieOptions(HttpContext http) => new()
    {
        HttpOnly = true, // JavaScript cannot read it.
        Secure = true, // Only HTTPS. Browsers also accept http://localhost.
        SameSite = SameSiteMode.Strict, // Other websites cannot send it.
        Path = $"{http.Request.PathBase}/api/v1/auth", // No other endpoint receives it.
        IsEssential = true,
    };
}
