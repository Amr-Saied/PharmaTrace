using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Application.Identity;

public sealed partial class AuthService(
    IIdentityStore store,
    IPasswords passwords,
    IAccessTokenIssuer accessTokens,
    TimeProvider time,
    ILogger<AuthService> logger)
{
    /// <summary>It never says if the email or the password is wrong.</summary>
    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await store.FindUserByEmailAsync(request.Email.Trim(), cancellationToken);

        if (!passwords.Check(user, request.Password) || user is null)
        {
            LogLoginRefused();
            return new(LoginStatus.WrongEmailOrPassword);
        }

        // Only a person who knows the password learns that the account is not active.
        if (!user.CanSignIn)
        {
            LogNotActive(user.Id);
            return new(LoginStatus.NotActive);
        }

        LogLoggedIn(user.Id);
        return new(LoginStatus.Success, await StartSessionAsync(user, cancellationToken));
    }

    /// <summary>Returns null if the current password is wrong. All other logins of this user end.</summary>
    public async Task<AuthSession?> ChangePasswordAsync(
        Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await store.FindUserAsync(userId, cancellationToken);
        if (!passwords.Check(user, request.CurrentPassword) || user is not { CanSignIn: true })
        {
            return null;
        }

        user.ChangePassword(passwords.Hash(request.NewPassword));
        await store.SavePasswordAsync(user, cancellationToken);
        await store.RevokeAllRefreshTokensAsync(user.Id, time.GetUtcNow(), cancellationToken);

        LogPasswordChanged(user.Id);
        return await StartSessionAsync(user, cancellationToken);
    }

    /// <summary>Returns null if the refresh token cannot be used.</summary>
    public async Task<AuthSession?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var current = await store.FindRefreshTokenAsync(Hash(refreshToken), cancellationToken);

        if (current is null)
        {
            return null;
        }

        // A used token came back. Maybe somebody stole it, so every login of this user ends.
        if (current.IsRevoked)
        {
            await store.RevokeAllRefreshTokensAsync(current.UserId, now, cancellationToken);
            LogTokenReused(current.UserId);
            return null;
        }

        if (current.IsExpired(now))
        {
            return null;
        }

        // Read the user again, so a deactivated user or company takes effect here.
        var user = await store.FindUserAsync(current.UserId, cancellationToken);
        if (user is not { CanSignIn: true })
        {
            return null;
        }

        var (value, token) = CreateRefreshToken(user.Id);
        return await store.ReplaceRefreshTokenAsync(current.Id, token, now, cancellationToken)
            ? CreateSession(user, value, token)
            : null;
    }

    /// <summary>Ends only this login. Other devices of the same user stay logged in.</summary>
    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var current = await store.FindRefreshTokenAsync(Hash(refreshToken), cancellationToken);
        if (current is not null)
        {
            await store.RevokeRefreshTokenAsync(current.Id, time.GetUtcNow(), cancellationToken);
        }
    }

    private async Task<AuthSession> StartSessionAsync(User user, CancellationToken cancellationToken)
    {
        var (value, token) = CreateRefreshToken(user.Id);
        await store.AddRefreshTokenAsync(token, cancellationToken);
        return CreateSession(user, value, token);
    }

    private AuthSession CreateSession(User user, string refreshTokenValue, RefreshToken refreshToken) =>
        new(
            accessTokens.Issue(user),
            new NewRefreshToken(refreshTokenValue, refreshToken.ExpiresAt),
            new SignedInUserDto(user.Email, user.Role, user.Company?.Name, user.MustChangePassword));

    private (string Value, RefreshToken Token) CreateRefreshToken(Guid userId)
    {
        var value = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        return (value, new RefreshToken(Guid.CreateVersion7(), userId, Hash(value), time.GetUtcNow()));
    }

    // A fast hash is safe here because the token is 32 random bytes. Passwords need a slow hash.
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    [LoggerMessage(LogLevel.Information, "User {UserId} logged in")]
    private partial void LogLoggedIn(Guid userId);

    [LoggerMessage(LogLevel.Warning, "Login refused: wrong email or password")]
    private partial void LogLoginRefused();

    [LoggerMessage(LogLevel.Warning, "Login refused: user {UserId} or the company is not active")]
    private partial void LogNotActive(Guid userId);

    [LoggerMessage(LogLevel.Information, "User {UserId} changed the password")]
    private partial void LogPasswordChanged(Guid userId);

    [LoggerMessage(LogLevel.Warning, "A used refresh token came back for user {UserId}. All logins of this user ended")]
    private partial void LogTokenReused(Guid userId);
}
