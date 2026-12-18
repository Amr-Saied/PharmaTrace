using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Tracing;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Application.Packing;

/// <summary>Puts closed cartons on a pallet, then closes it. Batches and products may be mixed.</summary>
public sealed class PalletService(
    IPackingStore store,
    UnitOpening opening,
    ICompanyDirectory companies,
    ITraceLog trace,
    TimeProvider time)
{
    // The SSCC of a carton starts with 0, a pallet with 1.
    private const char PalletExtensionDigit = '1';

    public async Task<Page<PalletDto>> ListAsync(PalletListRequest request, CancellationToken cancellationToken)
    {
        var page = await store.ListPalletsAsync(request, cancellationToken);
        var items = new List<PalletDto>();
        foreach (var pallet in page.Items)
        {
            items.Add(await ToDtoAsync(pallet, cancellationToken));
        }

        return new Page<PalletDto>(items, page.PageNumber, page.PageSize, page.Total);
    }

    public async Task<PackingResult<PalletDto>> GetAsync(Guid palletId, CancellationToken cancellationToken) =>
        await FindAsync(palletId, cancellationToken) is { } pallet
            ? new(PackingStatus.Done, await ToDtoAsync(pallet, cancellationToken))
            : new(PackingStatus.NotFound);

    public async Task<PackingResult<PalletDto>> OpenAsync(
        OpenPalletRequest request, CancellationToken cancellationToken)
    {
        var unit = await opening.PrepareAsync(request.LocationId, PalletExtensionDigit, cancellationToken);
        if (unit.Problem is { } problem)
        {
            return new(problem);
        }

        var pallet = LogisticUnit.OpenPallet(
            Guid.CreateVersion7(), unit.Sscc, unit.CompanyId, request.LocationId, time.GetUtcNow());
        store.Add(pallet);
        return await SaveAsync(pallet, cancellationToken);
    }

    public async Task<PackingResult<PalletScanResultDto>> ScanAsync(
        Guid palletId, ScanRequest request, CancellationToken cancellationToken)
    {
        // Two tries: if another request changed the pallet or the carton a moment ago, read both again.
        for (var attempt = 1; ; attempt++)
        {
            var pallet = await FindAsync(palletId, cancellationToken);
            if (pallet is null)
            {
                return new(PackingStatus.NotFound);
            }

            var sscc = Sscc.Read(request.Code);
            var carton = sscc is null ? null : await store.FindBySsccAsync(sscc, cancellationToken);
            if (Check(pallet, sscc, carton) is { } refusal)
            {
                var message = await ExplainAsync(refusal, carton, cancellationToken);
                return new(PackingStatus.Done, new PalletScanResultDto(
                    false, refusal, message, sscc, await ToDtoAsync(pallet, cancellationToken)));
            }

            pallet.AddCarton(carton!);
            if (await store.SaveAsync(cancellationToken) is SaveStatus.Saved)
            {
                return new(PackingStatus.Done, new PalletScanResultDto(
                    true, null, $"Carton {pallet.CartonCount} is on the pallet. Scan the next carton.", sscc,
                    await ToDtoAsync(pallet, cancellationToken)));
            }

            store.Forget();
            if (attempt == 2)
            {
                return new(PackingStatus.ChangedByAnother);
            }
        }
    }

    public async Task<PackingResult<PalletDto>> RemoveAsync(
        Guid palletId, Guid cartonId, CancellationToken cancellationToken)
    {
        var pallet = await FindAsync(palletId, cancellationToken);
        if (pallet is null)
        {
            return new(PackingStatus.NotFound);
        }

        if (pallet.Status is not UnitStatus.Open)
        {
            return new(PackingStatus.NotOpen);
        }

        var carton = await store.FindAsync(UnitType.Carton, cartonId, cancellationToken);
        if (carton?.ParentId != pallet.Id)
        {
            return new(PackingStatus.NotFound);
        }

        pallet.RemoveCarton(carton);
        return await SaveAsync(pallet, cancellationToken);
    }

    /// <summary>The pallet and its trace event are saved together, or nothing is saved.</summary>
    public async Task<PackingResult<PalletDto>> CloseAsync(Guid palletId, CancellationToken cancellationToken)
    {
        var pallet = await FindAsync(palletId, cancellationToken);
        if (pallet is not { CanClose: true })
        {
            return new(pallet is null ? PackingStatus.NotFound
                : pallet.Status is UnitStatus.Open ? PackingStatus.Empty
                : PackingStatus.NotOpen);
        }

        var now = time.GetUtcNow();
        pallet.Close(now);
        var cartonIds = await store.ListCartonIdsAsync(pallet.Id, cancellationToken);
        trace.Record(TraceEventType.Aggregation, pallet.LocationId, now,
            cartonIds.Select(cartonId => new TraceItem(null, cartonId, pallet.Id)));

        // The row version of the pallet stops a scan that arrives at the same moment.
        return await SaveAsync(pallet, cancellationToken);
    }

    private static PalletScanRefusal? Check(LogisticUnit pallet, string? sscc, LogisticUnit? carton) => carton switch
    {
        _ when pallet.Status is not UnitStatus.Open => PalletScanRefusal.PalletNotOpen,
        _ when sscc is null => PalletScanRefusal.UnreadableCode,
        null => PalletScanRefusal.UnknownCarton,
        { Type: not UnitType.Carton } => PalletScanRefusal.NotACarton,
        { ParentId: { } parent } when parent == pallet.Id => PalletScanRefusal.AlreadyOnThisPallet,
        { ParentId: not null } => PalletScanRefusal.OnAnotherPallet,
        { ShipmentId: not null } => PalletScanRefusal.InShipment,
        { Status: not UnitStatus.Closed } => PalletScanRefusal.CartonOpen,
        _ when carton.LocationId != pallet.LocationId => PalletScanRefusal.OtherPlace,
        _ => null,
    };

    private async Task<string> ExplainAsync(
        PalletScanRefusal refusal, LogisticUnit? carton, CancellationToken cancellationToken) => refusal switch
        {
            PalletScanRefusal.UnreadableCode => "This is not a carton code. Scan the label of the carton.",
            PalletScanRefusal.UnknownCarton => "Your factory has no carton with this code. Put it aside.",
            PalletScanRefusal.NotACarton => "This is the code of a pallet. Scan a carton.",
            PalletScanRefusal.CartonOpen => "This carton is still open. Close it first.",
            PalletScanRefusal.AlreadyOnThisPallet => "Already on this pallet. Scan the next carton.",
            PalletScanRefusal.OnAnotherPallet =>
                $"Already on pallet {await store.FindSsccAsync(carton!.ParentId!.Value, cancellationToken)}. Put it aside.",
            PalletScanRefusal.InShipment => "This carton is in a shipment. Put it aside.",
            PalletScanRefusal.OtherPlace =>
                $"This carton belongs to {(await companies.FindLocationAsync(carton!.LocationId, cancellationToken))?.Name}. Put it aside.",
            _ => "This pallet is closed. Open a new pallet.",
        };

    private Task<LogisticUnit?> FindAsync(Guid palletId, CancellationToken cancellationToken) =>
        store.FindAsync(UnitType.Pallet, palletId, cancellationToken);

    private async Task<PackingResult<PalletDto>> SaveAsync(LogisticUnit pallet, CancellationToken cancellationToken) =>
        await store.SaveAsync(cancellationToken) is SaveStatus.Saved
            ? new(PackingStatus.Done, await ToDtoAsync(pallet, cancellationToken))
            : new(PackingStatus.ChangedByAnother);

    private async Task<PalletDto> ToDtoAsync(LogisticUnit pallet, CancellationToken cancellationToken) => new(
        pallet.Id, pallet.Sscc, pallet.Status, pallet.LocationId,
        (await companies.FindLocationAsync(pallet.LocationId, cancellationToken))?.Name ?? "",
        pallet.CartonCount, pallet.OpenedAt, pallet.ClosedAt, pallet.ShipmentId);
}
