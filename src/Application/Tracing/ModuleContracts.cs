using PharmaTrace.Domain.Common;

namespace PharmaTrace.Application.Tracing;

// What the other modules may use from Tracing.

/// <summary>A box (BoxId) or a carton or pallet (UnitId), and the unit it went into.</summary>
public sealed record TraceItem(long? BoxId, Guid? UnitId, Guid? ParentUnitId);

/// <summary>Adds trace events. They are saved with the next change, or not at all, and never change later.</summary>
public interface ITraceLog
{
    void Record(TraceEventType type, Guid locationId, DateTimeOffset happenedAt, IEnumerable<TraceItem> items);
}
