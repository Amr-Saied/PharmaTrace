using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Serialization;

internal sealed class BoxStore(PharmaTraceDbContext db) : IBoxStore
{
    public Task<Page<BoxRow>> ListAsync(Guid batchId, BoxListRequest request, CancellationToken cancellationToken)
    {
        var serial = request.Serial?.Trim().ToUpperInvariant();

        return db.Boxes.AsNoTracking()
            .Where(box => box.BatchId == batchId)
            .Where(box => string.IsNullOrEmpty(serial) || box.Serial.StartsWith(serial))
            .OrderBy(box => box.Id)
            .Select(box => new BoxRow(box.Id, box.Serial, box.Status))
            .ToPageAsync(request, cancellationToken);
    }

    public async Task<IReadOnlyList<(Guid BatchId, int Waiting)>> CountWaitingAsync(
        CancellationToken cancellationToken)
    {
        var rows = await db.Boxes.AsNoTracking()
            .Where(box => box.Status == BoxStatus.SerialReserved)
            .GroupBy(box => box.BatchId)
            .Select(group => new { BatchId = group.Key, FirstId = group.Min(box => box.Id), Waiting = group.Count() })
            .OrderBy(row => row.FirstId)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => (row.BatchId, row.Waiting))];
    }

    public async Task<IReadOnlyList<BoxRow>> ListWaitingAsync(
        Guid batchId, long afterId, int count, CancellationToken cancellationToken) =>
        await db.Boxes.AsNoTracking()
            .Where(box => box.BatchId == batchId && box.Status == BoxStatus.SerialReserved && box.Id > afterId)
            .OrderBy(box => box.Id)
            .Take(count)
            .Select(box => new BoxRow(box.Id, box.Serial, box.Status))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<BoxStatus, int>> CountByStatusAsync(
        Guid batchId, CancellationToken cancellationToken) =>
        await db.Boxes.AsNoTracking()
            .Where(box => box.BatchId == batchId)
            .GroupBy(box => box.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Status, row => row.Count, cancellationToken);

    public Task<Box?> FindForLineAsync(Guid productId, string serial, CancellationToken cancellationToken) =>
        db.Boxes.IgnoreQueryFilters()
            .SingleOrDefaultAsync(box => box.ProductId == productId && box.Serial == serial, cancellationToken);

    public Task<SaveStatus> SaveAsync(CancellationToken cancellationToken) => db.TrySaveAsync(cancellationToken);

    public async Task<SaveStatus> SaveWithBoxesAsync(
        Guid productId, Guid batchId, IReadOnlyCollection<string> serials, CancellationToken cancellationToken)
    {
        // Leaving this method without a commit takes everything back.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // The batch first: if two users start it together, the second one stops here.
        var status = await db.TrySaveAsync(cancellationToken);
        if (status is not SaveStatus.Saved)
        {
            return status;
        }

        try
        {
            await db.InsertBoxesAsync(productId, batchId, serials, cancellationToken);
        }
        catch (SqlException exception) when (SaveExtensions.IsDuplicate(exception))
        {
            return SaveStatus.AlreadyExists;
        }

        await transaction.CommitAsync(cancellationToken);
        return SaveStatus.Saved;
    }
}
