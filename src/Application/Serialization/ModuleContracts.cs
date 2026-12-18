namespace PharmaTrace.Application.Serialization;

// What the other modules may use from Serialization. They never read its tables.

public enum BoxState
{
    /// <summary>The line has not checked the box yet.</summary>
    NotChecked,
    Good,
    Bad,

    /// <summary>In a closed carton.</summary>
    Packed,
}

public sealed record PackingBox(long Id, Guid ProductId, Guid BatchId, string Serial, BoxState State, Guid? CartonId);

/// <summary>Moves the boxes of the current user's factory into cartons and out of them.</summary>
public interface IBoxPacking
{
    /// <summary>Null if no box of the factory has this serial, or if more than one product has it.</summary>
    Task<PackingBox?> FindAsync(Guid? productId, string serial, CancellationToken cancellationToken);

    /// <summary>
    /// The change is saved with the next save. If another request takes the same box first,
    /// that save fails: the database row still says "in no carton" only for one of them.
    /// Returns false if the box cannot go in any more.
    /// </summary>
    Task<bool> PutInCartonAsync(long boxId, Guid cartonId, CancellationToken cancellationToken);

    Task TakeOutOfCartonAsync(long boxId, Guid cartonId, CancellationToken cancellationToken);

    Task<IReadOnlyList<long>> ListInCartonAsync(Guid cartonId, CancellationToken cancellationToken);

    /// <summary>Runs at once, so call it inside the transaction that closes the carton.</summary>
    Task MarkPackedAsync(Guid cartonId, CancellationToken cancellationToken);
}
