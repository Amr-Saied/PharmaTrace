using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Packing;
using PharmaTrace.Domain.Packing;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Packing;

/// <summary>
/// A shipment connects two companies, and the cartons on a received pallet still have the company
/// that packed them. So the reads here skip the company filter, and each one says who may see what.
/// </summary>
internal sealed class UnitShipping(PharmaTraceDbContext db, ICurrentUser currentUser) : IUnitShipping
{
    public async Task<ShippingUnit?> FindBySsccAsync(string sscc, CancellationToken cancellationToken)
    {
        var own = currentUser.CompanyId;
        return (await ReadAsync(unit => unit.Sscc == sscc && (unit.ParentId == null
            ? unit.CompanyId == own
            : db.LogisticUnits.Any(pallet => pallet.Id == unit.ParentId && pallet.CompanyId == own)),
            cancellationToken)).SingleOrDefault();
    }

    public async Task<ShippingUnit?> FindAnywhereAsync(string sscc, CancellationToken cancellationToken) =>
        (await ReadAsync(unit => unit.Sscc == sscc, cancellationToken)).SingleOrDefault();

    public Task<IReadOnlyList<ShippingUnit>> ListAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken cancellationToken) =>
        ReadAsync(unit => unitIds.Contains(unit.Id), cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListBatchIdsAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken cancellationToken) =>
        await db.LogisticUnits.IgnoreQueryFilters().AsNoTracking()
            .Where(unit => unit.BatchId != null
                && (unitIds.Contains(unit.Id) || unitIds.Contains(unit.ParentId!.Value)))
            .Select(unit => unit.BatchId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<bool> ReserveAsync(Guid unitId, Guid shipmentId, CancellationToken cancellationToken)
    {
        var unit = await db.LogisticUnits.SingleAsync(unit => unit.Id == unitId, cancellationToken);
        if (!unit.CanGoOnShipment)
        {
            return false;
        }

        unit.Reserve(shipmentId);
        return true;
    }

    public async Task ReleaseAsync(
        IReadOnlyCollection<Guid> unitIds, Guid shipmentId, CancellationToken cancellationToken) =>
        (await LoadAsync(unitIds, cancellationToken)).ForEach(unit => unit.Release(shipmentId));

    public async Task ShipAsync(
        IReadOnlyCollection<Guid> unitIds, Guid shipmentId, CancellationToken cancellationToken) =>
        (await LoadAsync(unitIds, cancellationToken)).ForEach(unit => unit.Ship(shipmentId));

    public async Task ReceiveAsync(
        IReadOnlyCollection<Guid> unitIds, Guid shipmentId, Guid companyId, Guid locationId,
        CancellationToken cancellationToken)
    {
        // Until this moment the units belong to the sender, so the filter would hide them.
        var arrived = await db.LogisticUnits.IgnoreQueryFilters()
            .Where(unit => unitIds.Contains(unit.Id)).ToListAsync(cancellationToken);
        arrived.ForEach(unit => unit.Receive(shipmentId, companyId, locationId));
    }

    private Task<List<LogisticUnit>> LoadAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken cancellationToken) =>
        db.LogisticUnits.Where(unit => unitIds.Contains(unit.Id)).ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<ShippingUnit>> ReadAsync(
        Expression<Func<LogisticUnit, bool>> which, CancellationToken cancellationToken)
    {
        var found = await db.LogisticUnits.IgnoreQueryFilters().AsNoTracking().Where(which)
            .Select(unit => new
            {
                unit.Id,
                unit.Sscc,
                unit.Type,
                unit.Status,
                unit.LocationId,
                unit.ShipmentId,
                unit.CartonCount,
                unit.BoxCount,
                PalletSscc = db.LogisticUnits.Where(pallet => pallet.Id == unit.ParentId)
                    .Select(pallet => pallet.Sscc).FirstOrDefault(),
                BoxesOnPallet = db.LogisticUnits.Where(carton => carton.ParentId == unit.Id)
                    .Sum(carton => carton.BoxCount),
            })
            .ToListAsync(cancellationToken);

        return [.. found.Select(unit => new ShippingUnit(
            unit.Id, unit.Sscc, unit.Type is UnitType.Pallet, StateOf(unit.Status), unit.LocationId,
            unit.PalletSscc, unit.ShipmentId, unit.CartonCount,
            unit.Type is UnitType.Pallet ? unit.BoxesOnPallet : unit.BoxCount))];
    }

    private static ShippingUnitState StateOf(UnitStatus status) => status switch
    {
        UnitStatus.Open => ShippingUnitState.Open,
        UnitStatus.Closed or UnitStatus.Received => ShippingUnitState.Ready,
        UnitStatus.InTransit => ShippingUnitState.InTransit,
        _ => throw new InvalidOperationException($"Unknown unit status {status}."),
    };
}
