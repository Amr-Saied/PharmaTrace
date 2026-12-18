using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Serialization;

internal sealed class BoxPacking(PharmaTraceDbContext db) : IBoxPacking
{
    public async Task<PackingBox?> FindAsync(Guid? productId, string serial, CancellationToken cancellationToken)
    {
        // A serial is unique for one product only. Two products could have the same one.
        var found = await db.Boxes.AsNoTracking()
            .Where(box => box.Serial == serial && (productId == null || box.ProductId == productId))
            .Take(2)
            .Select(box => new { box.Id, box.ProductId, box.BatchId, box.Serial, box.Status, box.CartonId })
            .ToListAsync(cancellationToken);

        return found is [var box]
            ? new PackingBox(box.Id, box.ProductId, box.BatchId, box.Serial, StateOf(box.Status), box.CartonId)
            : null;
    }

    public async Task<bool> PutInCartonAsync(long boxId, Guid cartonId, CancellationToken cancellationToken)
    {
        var box = await db.Boxes.SingleAsync(box => box.Id == boxId, cancellationToken);
        if (!box.CanGoIntoCarton)
        {
            return false;
        }

        box.PutInCarton(cartonId);
        return true;
    }

    public async Task TakeOutOfCartonAsync(long boxId, Guid cartonId, CancellationToken cancellationToken)
    {
        var box = await db.Boxes.SingleAsync(box => box.Id == boxId, cancellationToken);
        box.TakeOutOfCarton(cartonId);
    }

    public async Task<IReadOnlyList<long>> ListInCartonAsync(Guid cartonId, CancellationToken cancellationToken) =>
        await db.Boxes.AsNoTracking()
            .Where(box => box.CartonId == cartonId)
            .OrderBy(box => box.Id)
            .Select(box => box.Id)
            .ToListAsync(cancellationToken);

    // One UPDATE for all boxes, instead of loading up to 1,000 rows.
    public Task MarkPackedAsync(Guid cartonId, CancellationToken cancellationToken) =>
        db.Boxes
            .Where(box => box.CartonId == cartonId && box.Status == BoxStatus.Commissioned)
            .ExecuteUpdateAsync(set => set.SetProperty(box => box.Status, BoxStatus.Packed), cancellationToken);

    private static BoxState StateOf(BoxStatus status) => status switch
    {
        BoxStatus.SerialReserved => BoxState.NotChecked,
        BoxStatus.Commissioned => BoxState.Good,
        BoxStatus.Rejected => BoxState.Bad,
        BoxStatus.Packed => BoxState.Packed,
        _ => throw new InvalidOperationException($"Unknown box status {status}."),
    };
}
