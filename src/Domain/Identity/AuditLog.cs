namespace PharmaTrace.Domain.Identity;

/// <summary>Who did what in the administration. Rows are only added, never changed.</summary>
public sealed class AuditLog(Guid id, Guid userId, string action, Guid targetId, DateTimeOffset happenedAt)
{
    public Guid Id { get; private set; } = id;

    public Guid UserId { get; private set; } = userId;

    public string Action { get; private set; } = action;

    public Guid TargetId { get; private set; } = targetId;

    public DateTimeOffset HappenedAt { get; private set; } = happenedAt;
}
