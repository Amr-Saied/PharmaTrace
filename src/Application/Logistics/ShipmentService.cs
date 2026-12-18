using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Packing;
using PharmaTrace.Application.Tracing;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Logistics;

namespace PharmaTrace.Application.Logistics;

/// <summary>Prepares a shipment with scans, then sends it. Until then it can also be cancelled.</summary>
public sealed class ShipmentService(
    IShipmentStore store,
    IUnitShipping units,
    IBatchExpiry batches,
    ICompanyDirectory companies,
    IShippingPlaces places,
    ICurrentUser currentUser,
    ITraceLog trace,
    TimeProvider time)
{
    public async Task<Page<ShipmentDto>> ListAsync(ShipmentListRequest request, CancellationToken cancellationToken)
    {
        var page = await store.ListAsync(request, cancellationToken);
        return new(await ToDtosAsync(page.Items, cancellationToken), page.PageNumber, page.PageSize, page.Total);
    }

    public async Task<ShipmentResult<ShipmentDto>> GetAsync(Guid shipmentId, CancellationToken cancellationToken) =>
        await store.FindAsync(shipmentId, cancellationToken) is { } shipment
            ? new(ShipmentResultStatus.Done, await ToDtoAsync(shipment, cancellationToken))
            : new(ShipmentResultStatus.NotFound);

    public async Task<ShipmentResult<Page<ShipmentUnitDto>>> ListUnitsAsync(
        Guid shipmentId, ShipmentUnitListRequest request, CancellationToken cancellationToken)
    {
        if (await store.FindNumberAsync(shipmentId, cancellationToken) is null)
        {
            return new(ShipmentResultStatus.NotFound);
        }

        var page = await store.ListUnitIdsAsync(shipmentId, request, cancellationToken);
        var found = (await units.ListAsync(page.Items, cancellationToken)).ToDictionary(unit => unit.Id);
        var items = page.Items.Select(id => found[id]).Select(unit =>
            new ShipmentUnitDto(unit.Id, unit.Sscc, unit.IsPallet, unit.CartonCount, unit.BoxCount));
        return new(ShipmentResultStatus.Done,
            new Page<ShipmentUnitDto>([.. items], page.PageNumber, page.PageSize, page.Total));
    }

    public async Task<ShipmentResult<ShipmentDto>> CreateAsync(
        CreateShipmentRequest request, CancellationToken cancellationToken)
    {
        var companyId = currentUser.CompanyId
            ?? throw new InvalidOperationException("Only a user of a company can send.");
        var from = await companies.FindLocationAsync(request.FromLocationId, cancellationToken);
        if (from?.CompanyId != companyId)
        {
            return new(ShipmentResultStatus.NotOwnLocation);
        }

        if (await places.FindDestinationCompanyAsync(request.ToLocationId, cancellationToken) is not { } toCompanyId)
        {
            return new(ShipmentResultStatus.NotAllowedDestination);
        }

        var shipment = new Shipment(
            Guid.CreateVersion7(), await store.NextNumberAsync(cancellationToken), companyId, from.Id,
            toCompanyId, request.ToLocationId, time.GetUtcNow());
        store.Add(shipment);
        return await SaveAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentResult<ShipmentScanResultDto>> ScanAsync(
        Guid shipmentId, ShipmentScanRequest request, CancellationToken cancellationToken)
    {
        // Two tries: if another request changed the shipment or the unit a moment ago, read both again.
        for (var attempt = 1; ; attempt++)
        {
            var shipment = await store.FindAsync(shipmentId, cancellationToken);
            if (shipment is null)
            {
                return new(ShipmentResultStatus.NotFound);
            }

            var sscc = Sscc.Read(request.Code);
            var unit = sscc is null ? null : await units.FindBySsccAsync(sscc, cancellationToken);
            var refusal = Check(shipment, sscc, unit);
            var expired = refusal is null ? await FindExpiredAsync([unit!.Id], cancellationToken) : null;
            if (expired is not null)
            {
                refusal = ShipmentScanRefusal.Expired;
            }

            if (refusal is { } reason)
            {
                var message = await ExplainAsync(reason, unit, expired, cancellationToken);
                return new(ShipmentResultStatus.Done, new ShipmentScanResultDto(
                    false, reason, message, sscc, await ToDtoAsync(shipment, cancellationToken)));
            }

            if (await units.ReserveAsync(unit!.Id, shipment.Id, cancellationToken))
            {
                store.Add(shipment.Add(unit.Id, unit.IsPallet, time.GetUtcNow()));
                if (await store.SaveAsync(cancellationToken) is SaveStatus.Saved)
                {
                    var word = unit.IsPallet ? "Pallet" : "Carton";
                    return new(ShipmentResultStatus.Done, new ShipmentScanResultDto(
                        true, null, $"{word} is on the shipment. Scan the next one.", sscc,
                        await ToDtoAsync(shipment, cancellationToken)));
                }
            }

            store.Forget();
            if (attempt == 2)
            {
                return new(ShipmentResultStatus.ChangedByAnother);
            }
        }
    }

    public async Task<ShipmentResult<ShipmentDto>> RemoveAsync(
        Guid shipmentId, Guid unitId, CancellationToken cancellationToken)
    {
        var shipment = await store.FindAsync(shipmentId, cancellationToken);
        if (shipment is not { Status: ShipmentStatus.Draft })
        {
            return new(shipment is null ? ShipmentResultStatus.NotFound : ShipmentResultStatus.NotDraft);
        }

        var row = await store.FindUnitAsync(shipmentId, unitId, cancellationToken);
        var unit = row is null ? null : (await units.ListAsync([unitId], cancellationToken)).SingleOrDefault();
        if (unit is null)
        {
            return new(ShipmentResultStatus.NotFound);
        }

        shipment.Remove(unit.IsPallet);
        store.Remove(row!);
        await units.ReleaseAsync([unitId], shipmentId, cancellationToken);
        return await SaveAsync(shipment, cancellationToken);
    }

    /// <summary>The shipment, its units and the trace event are saved together, or nothing is saved.</summary>
    public async Task<ShipmentResult<ShipmentDto>> ShipAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await store.FindAsync(shipmentId, cancellationToken);
        if (shipment is not { CanShip: true })
        {
            return new(shipment is null ? ShipmentResultStatus.NotFound
                : shipment.Status is ShipmentStatus.Draft ? ShipmentResultStatus.Empty
                : ShipmentResultStatus.NotDraft);
        }

        // Both can change after the first scan: a company is closed, or a batch expires over night.
        if (await places.FindDestinationCompanyAsync(shipment.ToLocationId, cancellationToken) is null)
        {
            return new(ShipmentResultStatus.NotAllowedDestination);
        }

        var unitIds = (await store.LoadUnitsAsync(shipmentId, cancellationToken)).ConvertAll(unit => unit.UnitId);
        if (await FindExpiredAsync(unitIds, cancellationToken) is { } expired)
        {
            return new(ShipmentResultStatus.Expired, Detail: expired);
        }

        var now = time.GetUtcNow();
        shipment.Ship(now);
        await units.ShipAsync(unitIds, shipmentId, cancellationToken);
        trace.Record(TraceEventType.Shipping, shipment.FromLocationId, now,
            unitIds.Select(unitId => new TraceItem(null, unitId, null)));
        return await SaveAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentResult<ShipmentDto>> CancelAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await store.FindAsync(shipmentId, cancellationToken);
        if (shipment is not { Status: ShipmentStatus.Draft })
        {
            return new(shipment is null ? ShipmentResultStatus.NotFound : ShipmentResultStatus.NotDraft);
        }

        var rows = await store.LoadUnitsAsync(shipmentId, cancellationToken);
        shipment.Cancel(time.GetUtcNow());
        rows.ForEach(row => row.Release());
        await units.ReleaseAsync(rows.ConvertAll(row => row.UnitId), shipmentId, cancellationToken);
        return await SaveAsync(shipment, cancellationToken);
    }

    private static ShipmentScanRefusal? Check(Shipment shipment, string? sscc, ShippingUnit? unit) => unit switch
    {
        _ when shipment.Status is not ShipmentStatus.Draft => ShipmentScanRefusal.ShipmentNotDraft,
        _ when sscc is null => ShipmentScanRefusal.UnreadableCode,
        null => ShipmentScanRefusal.UnknownUnit,
        { PalletSscc: not null } => ShipmentScanRefusal.OnPallet,
        { ShipmentId: { } other } when other == shipment.Id => ShipmentScanRefusal.AlreadyInThisShipment,
        { State: ShippingUnitState.InTransit } => ShipmentScanRefusal.InTransit,
        { ShipmentId: not null } => ShipmentScanRefusal.InAnotherShipment,
        { State: ShippingUnitState.Open } => ShipmentScanRefusal.UnitOpen,
        _ when unit.LocationId != shipment.FromLocationId => ShipmentScanRefusal.OtherPlace,
        _ => null,
    };

    private async Task<string> ExplainAsync(
        ShipmentScanRefusal refusal, ShippingUnit? unit, string? expired, CancellationToken cancellationToken)
    {
        var word = unit is { IsPallet: true } ? "pallet" : "carton";
        return refusal switch
        {
            ShipmentScanRefusal.UnreadableCode => "This is not the code of a pallet or carton. Scan its label.",
            ShipmentScanRefusal.UnknownUnit => "Your company has no pallet or carton with this code. Put it aside.",
            ShipmentScanRefusal.UnitOpen => $"This {word} is still open. Close it first.",
            ShipmentScanRefusal.OnPallet => $"This carton is on pallet {unit!.PalletSscc}. Scan the pallet.",
            ShipmentScanRefusal.AlreadyInThisShipment => $"This {word} is already on this shipment. Scan the next one.",
            ShipmentScanRefusal.InAnotherShipment =>
                $"This {word} is on shipment {NumberText(await store.FindNumberAsync(unit!.ShipmentId!.Value, cancellationToken))}. Put it aside.",
            ShipmentScanRefusal.InTransit => $"This {word} has left with another shipment. Put it aside.",
            ShipmentScanRefusal.OtherPlace =>
                $"This {word} belongs to {(await companies.FindLocationAsync(unit!.LocationId, cancellationToken))?.Name}. Put it aside.",
            ShipmentScanRefusal.Expired => $"Batch {expired} is expired. This {word} cannot be sent.",
            _ => "This shipment cannot change any more.",
        };
    }

    /// <summary>The numbers of the expired batches in these units, or null.</summary>
    private async Task<string?> FindExpiredAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken cancellationToken)
    {
        var batchIds = await units.ListBatchIdsAsync(unitIds, cancellationToken);
        var expired = await batches.ListExpiredAsync(batchIds, cancellationToken);
        return expired.Count == 0 ? null : string.Join(", ", expired);
    }

    private async Task<ShipmentResult<ShipmentDto>> SaveAsync(Shipment shipment, CancellationToken cancellationToken) =>
        await store.SaveAsync(cancellationToken) is SaveStatus.Saved
            ? new(ShipmentResultStatus.Done, await ToDtoAsync(shipment, cancellationToken))
            : new(ShipmentResultStatus.ChangedByAnother);

    private static string NumberText(long? number) => $"SH-{number}";

    private async Task<ShipmentDto> ToDtoAsync(Shipment shipment, CancellationToken cancellationToken) =>
        (await ToDtosAsync([shipment], cancellationToken)).Single();

    private async Task<IReadOnlyList<ShipmentDto>> ToDtosAsync(
        IReadOnlyList<Shipment> shipments, CancellationToken cancellationToken)
    {
        var names = await places.GetAsync(
            [.. shipments.SelectMany(shipment => new[] { shipment.FromLocationId, shipment.ToLocationId }).Distinct()],
            cancellationToken);
        return
        [
            .. shipments.Select(shipment => new ShipmentDto(
                shipment.Id, NumberText(shipment.Number), shipment.Status, shipment.FromLocationId,
                names[shipment.FromLocationId], names[shipment.ToLocationId], shipment.PalletCount,
                shipment.CartonCount, shipment.CreatedAt, shipment.ShippedAt, shipment.CancelledAt)),
        ];
    }
}
