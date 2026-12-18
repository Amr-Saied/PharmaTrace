using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Catalog;

internal sealed class BatchExpiry(PharmaTraceDbContext db, TimeProvider time) : IBatchExpiry
{
    public async Task<IReadOnlyList<string>> ListExpiredAsync(
        IReadOnlyCollection<Guid> batchIds, CancellationToken cancellationToken)
    {
        // No company filter: a distributor must also see the expiry date of a factory's batch.
        // The caller asks only about batches in its own cartons, and gets only the batch number.
        var today = time.Today();
        return await db.Batches.IgnoreQueryFilters().AsNoTracking()
            .Where(batch => batchIds.Contains(batch.Id) && batch.ExpiryDate <= today)
            .OrderBy(batch => batch.BatchNumber)
            .Select(batch => batch.BatchNumber)
            .ToListAsync(cancellationToken);
    }
}
