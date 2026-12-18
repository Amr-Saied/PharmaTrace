using PharmaTrace.Domain.Common;

namespace PharmaTrace.Domain.Tracing;

/// <summary>
/// One fact in the life of boxes, cartons and pallets. It is never changed or deleted: a mistake
/// gets a new, correcting event. The database refuses every change to this table.
/// </summary>
public sealed class TraceEvent
{
    private readonly List<TraceEventItem> _items = [];

    public TraceEvent(
        Guid id, TraceEventType type, DateTimeOffset happenedAt, DateTimeOffset savedAt, Guid locationId, Guid userId,
        string? reason = null)
    {
        Id = id;
        Type = type;
        HappenedAt = happenedAt;
        SavedAt = savedAt;
        LocationId = locationId;
        UserId = userId;
        Reason = reason;
    }

    public Guid Id { get; private set; }

    public TraceEventType Type { get; private set; }

    /// <summary>When it happened in the real world.</summary>
    public DateTimeOffset HappenedAt { get; private set; }

    /// <summary>When the system saved it. It can be later, for example after a scanner was offline.</summary>
    public DateTimeOffset SavedAt { get; private set; }

    public Guid LocationId { get; private set; }

    public Guid UserId { get; private set; }

    public string? Reason { get; private set; }

    public IReadOnlyList<TraceEventItem> Items => _items;

    public void AddBox(long boxId, Guid? parentUnitId) => _items.Add(new TraceEventItem(Id, boxId, null, parentUnitId));

    public void AddUnit(Guid unitId, Guid? parentUnitId) => _items.Add(new TraceEventItem(Id, null, unitId, parentUnitId));
}

/// <summary>One box or one carton of an event. ParentUnitId is the carton or pallet it went into.</summary>
public sealed class TraceEventItem
{
    internal TraceEventItem(Guid eventId, long? boxId, Guid? unitId, Guid? parentUnitId)
    {
        EventId = eventId;
        BoxId = boxId;
        UnitId = unitId;
        ParentUnitId = parentUnitId;
    }

    public long Id { get; private set; }

    public Guid EventId { get; private set; }

    public long? BoxId { get; private set; }

    public Guid? UnitId { get; private set; }

    public Guid? ParentUnitId { get; private set; }
}
