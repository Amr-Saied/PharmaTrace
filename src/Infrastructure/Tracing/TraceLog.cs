using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Tracing;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Tracing;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Tracing;

internal sealed class TraceLog(PharmaTraceDbContext db, ICurrentUser currentUser, TimeProvider time) : ITraceLog
{
    public void Record(TraceEventType type, Guid locationId, DateTimeOffset happenedAt, IEnumerable<TraceItem> items)
    {
        var userId = currentUser.Id ?? throw new InvalidOperationException("A trace event needs a user.");
        var trace = new TraceEvent(Guid.CreateVersion7(), type, happenedAt, time.GetUtcNow(), locationId, userId);
        foreach (var item in items)
        {
            if (item.BoxId is { } boxId)
            {
                trace.AddBox(boxId, item.ParentUnitId);
            }
            else
            {
                trace.AddUnit(item.UnitId ?? throw new ArgumentException("An item needs a box or a unit."),
                    item.ParentUnitId);
            }
        }

        db.TraceEvents.Add(trace);
    }
}
