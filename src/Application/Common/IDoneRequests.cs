namespace PharmaTrace.Application.Common;

/// <summary>Makes a request safe to repeat (an idempotency key).</summary>
public interface IDoneRequests
{
    /// <summary>The current user already did exactly this with this key.</summary>
    Task<bool> WasDoneAsync(Guid key, string target, CancellationToken cancellationToken);

    /// <summary>It is saved with the next save, or not at all.</summary>
    void Remember(Guid key, string target);
}
