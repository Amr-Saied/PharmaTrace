using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Packing;
using PharmaTrace.Domain.Packing;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Packing;

internal sealed class PackingStore(PharmaTraceDbContext db) : IPackingStore
{
    public Task<Page<LogisticUnit>> ListAsync(CartonListRequest request, CancellationToken cancellationToken) =>
        db.LogisticUnits.AsNoTracking()
            .Where(unit => unit.Type == UnitType.Carton)
            .Where(unit => request.LocationId == null || unit.LocationId == request.LocationId)
            .Where(unit => request.Status == null || unit.Status == request.Status)
            .Where(unit => request.PalletId == null || unit.ParentId == request.PalletId)
            .OrderByDescending(unit => unit.OpenedAt).ThenBy(unit => unit.Id)
            .ToPageAsync(request, cancellationToken);

    public Task<Page<LogisticUnit>> ListPalletsAsync(
        PalletListRequest request, CancellationToken cancellationToken) =>
        db.LogisticUnits.AsNoTracking()
            .Where(unit => unit.Type == UnitType.Pallet)
            .Where(unit => request.LocationId == null || unit.LocationId == request.LocationId)
            .Where(unit => request.Status == null || unit.Status == request.Status)
            .OrderByDescending(unit => unit.OpenedAt).ThenBy(unit => unit.Id)
            .ToPageAsync(request, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListCartonIdsAsync(Guid palletId, CancellationToken cancellationToken) =>
        await db.LogisticUnits.AsNoTracking()
            .Where(unit => unit.ParentId == palletId)
            .OrderBy(unit => unit.Id)
            .Select(unit => unit.Id)
            .ToListAsync(cancellationToken);

    public Task<LogisticUnit?> FindAsync(UnitType type, Guid unitId, CancellationToken cancellationToken) =>
        db.LogisticUnits.SingleOrDefaultAsync(unit => unit.Id == unitId && unit.Type == type, cancellationToken);

    public Task<LogisticUnit?> FindBySsccAsync(string sscc, CancellationToken cancellationToken) =>
        db.LogisticUnits.SingleOrDefaultAsync(unit => unit.Sscc == sscc, cancellationToken);

    public Task<string?> FindSsccAsync(Guid unitId, CancellationToken cancellationToken) =>
        db.LogisticUnits.AsNoTracking()
            .Where(unit => unit.Id == unitId)
            .Select(unit => unit.Sscc)
            .SingleOrDefaultAsync(cancellationToken);

    // ToListAsync, not SingleAsync: SingleAsync puts the query in a subquery, and SQL Server
    // allows NEXT VALUE FOR only in a plain SELECT.
    public async Task<long> NextSsccNumberAsync(CancellationToken cancellationToken) =>
        (await db.Database
            .SqlQueryRaw<long>($"SELECT NEXT VALUE FOR [{LogisticUnitConfiguration.SsccSequence}] AS [Value]")
            .ToListAsync(cancellationToken))
        .Single();

    public void Add(LogisticUnit unit) => db.LogisticUnits.Add(unit);

    public Task<SaveStatus> SaveAsync(CancellationToken cancellationToken) => db.TrySaveAsync(cancellationToken);

    public async Task<SaveStatus> SaveAsync(
        Func<CancellationToken, Task> alsoInTheTransaction, CancellationToken cancellationToken)
    {
        // Leaving this method without a commit takes everything back.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var status = await db.TrySaveAsync(cancellationToken);
        if (status is not SaveStatus.Saved)
        {
            return status;
        }

        await alsoInTheTransaction(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return SaveStatus.Saved;
    }

    public void Forget() => db.ChangeTracker.Clear();
}
