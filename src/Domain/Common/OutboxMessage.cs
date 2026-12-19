namespace PharmaTrace.Domain.Common;

/// <summary>
/// A message that waits in the database until RabbitMQ has it. It is saved together with the change
/// that it reports, so there is never a change without its message, or a message without its change.
/// </summary>
public sealed class OutboxMessage(Guid id, string queue, string content, DateTimeOffset createdAt)
{
    public Guid Id { get; private set; } = id;

    public string Queue { get; private set; } = queue;

    /// <summary>JSON.</summary>
    public string Content { get; private set; } = content;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    public DateTimeOffset? SentAt { get; private set; }

    public void MarkSent(DateTimeOffset now) => SentAt = now;
}
