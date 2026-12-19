namespace PharmaTrace.Domain.Common;

/// <summary>
/// Remembers that a request was done. The browser makes one key for one click. If the answer gets
/// lost and the browser asks again with the same key, the work is not done twice.
/// </summary>
public sealed class IdempotencyKey(Guid userId, Guid key, string target, DateTimeOffset createdAt)
{
    public Guid UserId { get; private set; } = userId;

    public Guid Key { get; private set; } = key;

    /// <summary>What was done, for example "receive/(shipment id)".</summary>
    public string Target { get; private set; } = target;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
}
