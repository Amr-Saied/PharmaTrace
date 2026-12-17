using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Application.Identity;

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record SignedInUserDto(string Email, Role Role, string? CompanyName, bool MustChangePassword);

/// <summary>A successful login. The API sends the refresh token only inside a secure cookie.</summary>
public sealed record AuthSession(AccessToken AccessToken, NewRefreshToken RefreshToken, SignedInUserDto User);

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public sealed record NewRefreshToken(string Value, DateTimeOffset ExpiresAt);

public enum LoginStatus
{
    Success,
    WrongEmailOrPassword,
    NotActive,
}

public sealed record LoginResult(LoginStatus Status, AuthSession? Session = null);

public interface IIdentityStore
{
    /// <summary>Reads a user with the company, before anybody is signed in.</summary>
    Task<User?> FindUserByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>Reads a user with the company, before anybody is signed in.</summary>
    Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken);

    Task SavePasswordAsync(User user, CancellationToken cancellationToken);

    Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken);

    Task AddRefreshTokenAsync(RefreshToken token, CancellationToken cancellationToken);

    /// <summary>Returns false if another request used the old token first.</summary>
    Task<bool> ReplaceRefreshTokenAsync(
        Guid oldTokenId, RefreshToken newToken, DateTimeOffset now, CancellationToken cancellationToken);

    Task RevokeRefreshTokenAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken);

    Task RevokeAllRefreshTokensAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IPasswords
{
    string Hash(string password);

    /// <summary>With no user it does the same slow work, so the answer time does not show which emails exist.</summary>
    bool Check(User? user, string password);
}

public interface IAccessTokenIssuer
{
    AccessToken Issue(User user);
}
