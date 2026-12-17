using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Serialization;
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
