namespace PharmaTrace.Domain.Identity;

/// <summary>Keeps a user logged in. It works once: each use replaces it with a new one.</summary>
public sealed class RefreshToken
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public RefreshToken(Guid id, Guid userId, string tokenHash, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        Id = id;
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAt = createdAt + Lifetime;
    }

    // For EF Core.
    private RefreshToken() => TokenHash = string.Empty;

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>Only the hash is saved, so a stolen database contains no usable token.</summary>
    public string TokenHash { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;
}
