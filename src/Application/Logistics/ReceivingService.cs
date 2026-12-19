using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Packing;
using PharmaTrace.Application.Tracing;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Logistics;

namespace PharmaTrace.Application.Logistics;

/// <summary>The destination scans what arrived, then finishes. A missing unit can still come later.</summary>
public sealed class ReceivingService(
    IShipmentStore store,
    IUnitShipping units,
    IDoneRequests doneRequests,
    IOutbox outbox,
    ShipmentViews views,
    ICurrentUser currentUser,
    ITraceLog trace,
    TimeProvider time)
{
    public async Task<ShipmentResult<ArrivalResultDto>> ScanAsync(
        Guid shipmentId, ShipmentScanRequest request, CancellationToken cancellationToken)
    {
        // Two tries: if another request changed the shipment a moment ago, read it again.
        for (var attempt = 1; ; attempt++)
        {
            var (shipment, problem) = await FindAsync(shipmentId, cancellationToken);
            if (shipment is null)
            {
                return new(problem);
            }

            var sscc = Sscc.Read(request.Code);
            var unit = sscc is null ? null : await units.FindAnywhereAsync(sscc, cancellationToken);
            var row = unit is null ? null : await store.FindUnitAsync(shipmentId, unit.Id, cancellationToken);
            var refusal = await CheckAsync(shipment, sscc, unit, row, cancellationToken);
            var isLate = shipment.Status is ShipmentStatus.ReceivedWithDifferences;

            if (refusal is null)
            {
                await ArriveAsync(shipment, row!, unit!.IsPallet, isLate, cancellationToken);
            }
            else if (refusal is ArrivalRefusal.NotInShipment
                && !await store.HasExtraAsync(shipmentId, sscc!, cancellationToken))
            {
                var userId = currentUser.Id ?? throw new InvalidOperationException("A scan needs a user.");
                store.Add(new ShipmentExtra(shipmentId, sscc!, time.GetUtcNow(), userId));
            }

            if (await store.SaveAsync(cancellationToken) is SaveStatus.Saved)
            {
                return new(ShipmentResultStatus.Done, new ArrivalResultDto(
                    refusal is null, refusal is null && isLate, refusal, Explain(refusal, unit, row, isLate), sscc,
                    await views.ToDtoAsync(shipment, cancellationToken)));
            }

            store.Forget();
            if (attempt == 2)
            {
                return new(ShipmentResultStatus.ChangedByAnother);
            }
        }
    }

    /// <summary>
    /// The destination finishes. The shipment, its units, the trace event and the message are saved
    /// together, or nothing is saved. With the same key a second time, nothing changes.
    /// </summary>
    public async Task<ShipmentResult<ShipmentDto>> ReceiveAsync(
        Guid shipmentId, Guid requestKey, CancellationToken cancellationToken)
    {
        var target = $"receive/{shipmentId}";

        // Two tries: a scan of a colleague, or the same request again, can come at the same moment.
        for (var attempt = 1; ; attempt++)
        {
            var (shipment, problem) = await FindAsync(shipmentId, cancellationToken);
            if (shipment is null)
            {
                return new(problem);
            }

            if (await doneRequests.WasDoneAsync(requestKey, target, cancellationToken))
            {
                return new(ShipmentResultStatus.Done, await views.ToDtoAsync(shipment, cancellationToken));
            }

            if (!shipment.CanReceive)
            {
                return new(shipment.Status is ShipmentStatus.InTransit
                    ? ShipmentResultStatus.NothingArrived : ShipmentResultStatus.NotOnTheWay);
            }

            var now = time.GetUtcNow();
            shipment.Receive(now);
            var arrived = (await store.LoadUnitsAsync(shipmentId, cancellationToken))
                .FindAll(unit => unit.ArrivedAt is not null);
            await TakeOverAsync(shipment, arrived, now, cancellationToken);
            outbox.Add(ShipmentNews.Queue, ShipmentNews.For(
                shipment, shipment.IsComplete ? NoticeType.Received : NoticeType.ReceivedWithDifferences, now));
            doneRequests.Remember(requestKey, target);

            if (await store.SaveAsync(cancellationToken) is SaveStatus.Saved)
            {
                return new(ShipmentResultStatus.Done, await views.ToDtoAsync(shipment, cancellationToken));
            }

            store.Forget();
            if (attempt == 2)
            {
                return new(ShipmentResultStatus.ChangedByAnother);
            }
        }
    }

    /// <summary>The scanned units that were not in the shipment.</summary>
    public async Task<ShipmentResult<Page<ShipmentExtraDto>>> ListExtrasAsync(
        Guid shipmentId, ShipmentExtraListRequest request, CancellationToken cancellationToken) =>
        await store.FindNumberAsync(shipmentId, cancellationToken) is null
            ? new(ShipmentResultStatus.NotFound)
            : new(ShipmentResultStatus.Done, await store.ListExtrasAsync(shipmentId, request, cancellationToken));

    private async Task<(Shipment? Shipment, ShipmentResultStatus Problem)> FindAsync(
        Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await store.FindAsync(shipmentId, cancellationToken);
        return shipment is null ? (null, ShipmentResultStatus.NotFound)
            : shipment.ToCompanyId != currentUser.CompanyId ? (null, ShipmentResultStatus.NotDestination)
            : (shipment, ShipmentResultStatus.Done);
    }

    private async Task<ArrivalRefusal?> CheckAsync(
        Shipment shipment, string? sscc, ShippingUnit? unit, ShipmentUnit? row, CancellationToken cancellationToken)
    {
        if (!shipment.CanArrive)
        {
            return ArrivalRefusal.NothingExpected;
        }

        if (sscc is null)
        {
            return ArrivalRefusal.UnreadableCode;
        }

        if (row is not null)
        {
            return row.ArrivedAt is null ? null : ArrivalRefusal.AlreadyArrived;
        }

        // A carton can be on a pallet of this shipment. Then it is not extra: the pallet counts.
        var pallet = unit?.PalletSscc is { } palletSscc
            ? await units.FindAnywhereAsync(palletSscc, cancellationToken)
            : null;
        return pallet is not null && await store.FindUnitAsync(shipment.Id, pallet.Id, cancellationToken) is not null
            ? ArrivalRefusal.OnPallet
            : ArrivalRefusal.NotInShipment;
    }

    private async Task ArriveAsync(
        Shipment shipment, ShipmentUnit row, bool isPallet, bool isLate, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        shipment.Arrive(row, isPallet, now);
        if (isLate)
        {
            // Nobody presses "Finish" again, so a late unit is received at once, with its own trace event.
            await TakeOverAsync(shipment, [row], now, cancellationToken);
            outbox.Add(ShipmentNews.Queue, ShipmentNews.For(shipment, NoticeType.LateArrival, now));
        }
    }

    /// <summary>The units now belong to the destination. The missing ones do not change.</summary>
    private async Task TakeOverAsync(
        Shipment shipment, List<ShipmentUnit> arrived, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var unitIds = arrived.ConvertAll(unit => unit.UnitId);
        arrived.ForEach(unit => unit.Release());
        await units.ReceiveAsync(
            unitIds, shipment.Id, shipment.ToCompanyId, shipment.ToLocationId, cancellationToken);
        trace.Record(TraceEventType.Receiving, shipment.ToLocationId, now,
            unitIds.Select(unitId => new TraceItem(null, unitId, null)));
    }

    private static string Explain(ArrivalRefusal? refusal, ShippingUnit? unit, ShipmentUnit? row, bool isLate)
    {
        // Say "pallet" or "carton" only for a unit of this shipment. Others belong to somebody else.
        var word = row is null ? "unit" : unit!.IsPallet ? "pallet" : "carton";
        return refusal switch
        {
            null when isLate => $"This {word} was missing. It is saved as a late arrival.",
            null => $"This {word} is in the shipment. Scan the next one.",
            ArrivalRefusal.UnreadableCode => "This is not the code of a pallet or carton. Scan its label.",
            ArrivalRefusal.NotInShipment => "Not in this shipment. Put it aside. The scan is saved in the report.",
            ArrivalRefusal.OnPallet => $"This carton is on pallet {unit!.PalletSscc}. Scan the pallet.",
            ArrivalRefusal.AlreadyArrived => $"This {word} was scanned before. Scan the next one.",
            _ => "This shipment expects nothing more.",
        };
    }
}
