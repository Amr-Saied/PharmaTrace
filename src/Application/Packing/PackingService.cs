using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Application.Tracing;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Application.Packing;

/// <summary>Packs the good boxes of one batch into a carton, then closes it.</summary>
public sealed class PackingService(
    IPackingStore store,
    IBoxPacking boxes,
    IBatchProduction batches,
    ICompanyDirectory companies,
    ITraceLog trace,
    ICurrentUser currentUser,
    TimeProvider time)
{
    // The SSCC of a carton starts with 0, a pallet with 1. GS1 lets the company choose this digit.
    private const char CartonExtensionDigit = '0';

    public async Task<Page<CartonDto>> ListAsync(CartonListRequest request, CancellationToken cancellationToken)
    {
        var page = await store.ListAsync(request, cancellationToken);
        var items = new List<CartonDto>();
        foreach (var carton in page.Items)
        {
            items.Add(await ToDtoAsync(carton, cancellationToken));
        }

        return new Page<CartonDto>(items, page.PageNumber, page.PageSize, page.Total);
    }

    public async Task<PackingResult<CartonDto>> GetAsync(Guid cartonId, CancellationToken cancellationToken) =>
        await store.FindAsync(cartonId, cancellationToken) is { } carton
            ? new(PackingStatus.Done, await ToDtoAsync(carton, cancellationToken))
            : new(PackingStatus.NotFound);

    public async Task<PackingResult<CartonDto>> OpenCartonAsync(
        OpenCartonRequest request, CancellationToken cancellationToken)
    {
        var companyId = currentUser.CompanyId
            ?? throw new InvalidOperationException("Only a user of a factory can open a carton.");

        var location = await companies.FindLocationAsync(request.LocationId, cancellationToken);
        if (location?.CompanyId != companyId)
        {
            return new(PackingStatus.NotOwnLocation);
        }

        if (await companies.FindGs1PrefixAsync(companyId, cancellationToken) is not { } prefix)
        {
            return new(PackingStatus.NoGs1Prefix);
        }

        var sscc = Sscc.Create(CartonExtensionDigit, prefix, await store.NextSsccNumberAsync(cancellationToken));
        var carton = LogisticUnit.OpenCarton(Guid.CreateVersion7(), sscc, companyId, location.Id, time.GetUtcNow());
        store.Add(carton);

        return await store.SaveAsync(cancellationToken) is SaveStatus.Saved
            ? new(PackingStatus.Done, await ToDtoAsync(carton, cancellationToken))
            : new(PackingStatus.ChangedByAnother);
    }

    public async Task<PackingResult<ScanResultDto>> ScanAsync(
        Guid cartonId, ScanRequest request, CancellationToken cancellationToken)
    {
        // Two tries: if another request changed the carton or the box a moment ago, read both again.
        for (var attempt = 1; ; attempt++)
        {
            var carton = await store.FindAsync(cartonId, cancellationToken);
            if (carton is null)
            {
                return new(PackingStatus.NotFound);
            }

            var (refusal, box) = await CheckAsync(carton, request.Code, cancellationToken);
            if (refusal is not null)
            {
                return await RefuseAsync(carton, refusal.Value, box, cancellationToken);
            }

            var details = await batches.FindAsync(box!.BatchId, cancellationToken)
                ?? throw new InvalidOperationException("A box of the factory has a batch that the factory cannot see.");
            // False: another request took the box after the check. The next try finds out where it is.
            var saved = await boxes.PutInCartonAsync(box.Id, carton.Id, cancellationToken);
            if (saved)
            {
                carton.AddBox(box.ProductId, box.BatchId, details.BoxesPerCarton);
                saved = await store.SaveAsync(cancellationToken) is SaveStatus.Saved;
            }

            if (saved)
            {
                return new(PackingStatus.Done, new ScanResultDto(
                    true, null, $"Box {carton.BoxCount} is in the carton. Scan the next box.", box.Serial,
                    await ToDtoAsync(carton, cancellationToken)));
            }

            store.Forget();
            if (attempt == 2)
            {
                return new(PackingStatus.ChangedByAnother);
            }
        }
    }

    /// <summary>Takes a box out of an open carton, for example after a wrong scan.</summary>
    public async Task<PackingResult<CartonDto>> RemoveAsync(
        Guid cartonId, string serial, CancellationToken cancellationToken)
    {
        var carton = await store.FindAsync(cartonId, cancellationToken);
        if (carton is null)
        {
            return new(PackingStatus.NotFound);
        }

        if (carton.Status is not UnitStatus.Open)
        {
            return new(PackingStatus.NotOpen);
        }

        var box = await boxes.FindAsync(carton.ProductId, serial.Trim().ToUpperInvariant(), cancellationToken);
        if (box?.CartonId != carton.Id)
        {
            return new(PackingStatus.NotFound);
        }

        await boxes.TakeOutOfCartonAsync(box.Id, carton.Id, cancellationToken);
        carton.RemoveBox();

        return await store.SaveAsync(cancellationToken) is SaveStatus.Saved
            ? new(PackingStatus.Done, await ToDtoAsync(carton, cancellationToken))
            : new(PackingStatus.ChangedByAnother);
    }

    /// <summary>The carton, its boxes and the trace event change together, or nothing changes.</summary>
    public async Task<PackingResult<CartonDto>> CloseAsync(Guid cartonId, CancellationToken cancellationToken)
    {
        var carton = await store.FindAsync(cartonId, cancellationToken);
        if (carton is not { CanClose: true })
        {
            return new(carton is null ? PackingStatus.NotFound
                : carton.Status is UnitStatus.Open ? PackingStatus.Empty
                : PackingStatus.NotOpen);
        }

        var now = time.GetUtcNow();
        carton.Close(now);
        var boxIds = await boxes.ListInCartonAsync(carton.Id, cancellationToken);
        trace.Record(TraceEventType.Aggregation, carton.LocationId, now,
            boxIds.Select(boxId => new TraceItem(boxId, null, carton.Id)));

        // The row version of the carton stops a scan that arrives at the same moment.
        var status = await store.SaveAsync(
            token => boxes.MarkPackedAsync(carton.Id, token), cancellationToken);

        return status is SaveStatus.Saved
            ? new(PackingStatus.Done, await ToDtoAsync(carton, cancellationToken))
            : new(PackingStatus.ChangedByAnother);
    }

    private async Task<(ScanRefusal? Refusal, PackingBox? Box)> CheckAsync(
        LogisticUnit carton, string code, CancellationToken cancellationToken)
    {
        if (carton.Status is not UnitStatus.Open)
        {
            return (ScanRefusal.CartonNotOpen, null);
        }

        if (ScannedCode.Read(code) is not { } scanned)
        {
            return (ScanRefusal.UnreadableCode, null);
        }

        var productId = scanned.Gtin is null
            ? carton.ProductId
            : await batches.FindProductIdAsync(scanned.Gtin, cancellationToken);
        var box = scanned.Gtin is not null && productId is null
            ? null
            : await boxes.FindAsync(productId, scanned.Serial, cancellationToken);

        ScanRefusal? refusal = box switch
        {
            null => ScanRefusal.UnknownBox,
            { CartonId: { } inside } when inside == carton.Id => ScanRefusal.AlreadyInThisCarton,
            { CartonId: not null } => ScanRefusal.InAnotherCarton,
            { State: BoxState.NotChecked } => ScanRefusal.NotChecked,
            { State: BoxState.Bad } => ScanRefusal.Bad,
            _ => carton.CheckBox(box.BatchId) switch
            {
                PackRefusal.CartonNotOpen => ScanRefusal.CartonNotOpen,
                PackRefusal.OtherBatch => ScanRefusal.OtherBatch,
                PackRefusal.CartonFull => ScanRefusal.CartonFull,
                _ => null,
            },
        };
        return (refusal, box);
    }

    private async Task<PackingResult<ScanResultDto>> RefuseAsync(
        LogisticUnit carton, ScanRefusal refusal, PackingBox? box, CancellationToken cancellationToken)
    {
        var dto = await ToDtoAsync(carton, cancellationToken);
        var message = refusal switch
        {
            ScanRefusal.UnreadableCode => "This code cannot be read. Scan it again, or type the serial.",
            ScanRefusal.UnknownBox => "No box of your factory has this code. Put this box aside.",
            ScanRefusal.NotChecked => "The line has not checked this box yet. Put it aside.",
            ScanRefusal.Bad => "The camera marked this box as bad. Put it aside.",
            ScanRefusal.AlreadyInThisCarton => "Already in this carton. Put this box aside.",
            ScanRefusal.InAnotherCarton =>
                $"Already in carton {await store.FindSsccAsync(box!.CartonId!.Value, cancellationToken)}. Put this box aside.",
            ScanRefusal.OtherBatch =>
                $"This box is from batch {(await batches.FindAsync(box!.BatchId, cancellationToken))?.BatchNumber}. "
                + $"This carton is for batch {dto.BatchNumber}. Put it aside.",
            ScanRefusal.CartonFull => "The carton is full. Close it, then open a new one.",
            _ => "This carton is closed. Open a new carton.",
        };

        return new(PackingStatus.Done, new ScanResultDto(false, refusal, message, box?.Serial, dto));
    }

    private async Task<CartonDto> ToDtoAsync(LogisticUnit carton, CancellationToken cancellationToken)
    {
        var location = await companies.FindLocationAsync(carton.LocationId, cancellationToken);
        var batch = carton.BatchId is { } batchId ? await batches.FindAsync(batchId, cancellationToken) : null;

        return new CartonDto(
            carton.Id, carton.Sscc, carton.Status, carton.LocationId, location?.Name ?? "",
            carton.BatchId, batch?.ProductName, batch?.BatchNumber, batch?.ExpiryDate,
            carton.BoxCount, carton.Capacity, carton.OpenedAt, carton.ClosedAt);
    }
}
