using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Logistics;
using PharmaTrace.Domain.Logistics;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Logistics;

internal sealed class ShipmentStore(PharmaTraceDbContext db) : IShipmentStore
{
    public Task<Page<Shipment>> ListAsync(
        ShipmentListRequest request, Guid? companyId, CancellationToken cancellationToken) =>
        db.Shipments.AsNoTracking()
            .Where(shipment => request.Direction != ShipmentDirection.Outgoing || shipment.FromCompanyId == companyId)
            // A company also receives from its own other locations, but only what has left.
            .Where(shipment => request.Direction != ShipmentDirection.Incoming || (shipment.ToCompanyId == companyId
                && shipment.Status != ShipmentStatus.Draft && shipment.Status != ShipmentStatus.Cancelled))
            .Where(shipment => request.Status == null || shipment.Status == request.Status)
            .OrderByDescending(shipment => shipment.Number)
            .ToPageAsync(request, cancellationToken);

    public Task<Shipment?> FindAsync(Guid shipmentId, CancellationToken cancellationToken) =>
        db.Shipments.SingleOrDefaultAsync(shipment => shipment.Id == shipmentId, cancellationToken);

    public Task<long?> FindNumberAsync(Guid shipmentId, CancellationToken cancellationToken) =>
        db.Shipments.AsNoTracking()
            .Where(shipment => shipment.Id == shipmentId)
            .Select(shipment => (long?)shipment.Number)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Page<ShipmentUnit>> ListUnitsAsync(
        Guid shipmentId, ShipmentUnitListRequest request, CancellationToken cancellationToken) =>
        db.ShipmentUnits.AsNoTracking()
            .Where(unit => unit.ShipmentId == shipmentId)
            .OrderByDescending(unit => unit.AddedAt).ThenBy(unit => unit.UnitId)
            .ToPageAsync(request, cancellationToken);

    public Task<List<ShipmentUnit>> LoadUnitsAsync(Guid shipmentId, CancellationToken cancellationToken) =>
        db.ShipmentUnits.Where(unit => unit.ShipmentId == shipmentId).ToListAsync(cancellationToken);

    public Task<ShipmentUnit?> FindUnitAsync(Guid shipmentId, Guid unitId, CancellationToken cancellationToken) =>
        db.ShipmentUnits.SingleOrDefaultAsync(
            unit => unit.ShipmentId == shipmentId && unit.UnitId == unitId, cancellationToken);

    public Task<long> NextNumberAsync(CancellationToken cancellationToken) =>
        db.NextNumberAsync(ShipmentConfiguration.NumberSequence, cancellationToken);

    public Task<bool> HasExtraAsync(Guid shipmentId, string sscc, CancellationToken cancellationToken) =>
        db.ShipmentExtras.AnyAsync(
            extra => extra.ShipmentId == shipmentId && extra.Sscc == sscc, cancellationToken);

    public Task<Page<ShipmentExtraDto>> ListExtrasAsync(
        Guid shipmentId, ShipmentExtraListRequest request, CancellationToken cancellationToken) =>
        db.ShipmentExtras.AsNoTracking()
            .Where(extra => extra.ShipmentId == shipmentId)
            .OrderByDescending(extra => extra.ScannedAt).ThenBy(extra => extra.Sscc)
            .Select(extra => new ShipmentExtraDto(extra.Sscc, extra.ScannedAt))
            .ToPageAsync(request, cancellationToken);

    public void Add(ShipmentExtra extra) => db.ShipmentExtras.Add(extra);

    public void Add(Shipment shipment) => db.Shipments.Add(shipment);

    public void Add(ShipmentUnit unit) => db.ShipmentUnits.Add(unit);

    public void Remove(ShipmentUnit unit) => db.ShipmentUnits.Remove(unit);

    public Task<SaveStatus> SaveAsync(CancellationToken cancellationToken) => db.TrySaveAsync(cancellationToken);

    public void Forget() => db.ChangeTracker.Clear();
}
