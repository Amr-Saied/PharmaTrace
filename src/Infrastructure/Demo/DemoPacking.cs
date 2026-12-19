using Microsoft.EntityFrameworkCore;
using PharmaTrace.Domain.Catalog;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Domain.Packing;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Domain.Tracing;
using PharmaTrace.Infrastructure.Packing;
using PharmaTrace.Infrastructure.Persistence;
using PharmaTrace.Infrastructure.Serialization;

namespace PharmaTrace.Infrastructure.Demo;

/// <summary>
/// Cartons and pallets in every state: open, full, empty, closed, on a pallet and alone. They use
/// their own batches, so the batches for the line simulator still wait for it. A batch that is not
/// "planned" any more is left as it is, so a second run adds nothing.
/// </summary>
internal sealed class DemoPacking(PharmaTraceDbContext db, DateOnly today, DateTimeOffset now)
{
    private const int FullCarton = 50;

    /// <summary>Every 50th box is bad, so a batch of 500 gives 490 good boxes.</summary>
    private const int BadEvery = 50;

    private readonly PackingStore _store = new(db);
    private DateTimeOffset _clock = now.AddDays(-1);
    private int _added;

    public async Task<int> AddAsync(string nile, string delta, CancellationToken cancellationToken)
    {
        var main = await PlaceAsync(nile, "Main factory", cancellationToken);
        var warehouse = await PlaceAsync(nile, "Factory warehouse", cancellationToken);
        var deltaFactory = await PlaceAsync(delta, "Delta factory", cancellationToken);

        var first = await ProduceAsync("D003-01", cancellationToken);
        var second = await ProduceAsync("D006-01", cancellationToken);
        if (first is not null && second is not null)
        {
            // A closed pallet with two products, and an open one with a carton that is not full.
            await PalletAsync(main, close: true, [.. Full(first, 6), .. Full(second, 3)], cancellationToken);
            await PalletAsync(main, close: false, [.. Full(second, 1), (second, 28)], cancellationToken);

            // Closed cartons that wait for a pallet.
            await CartonAsync(main, first, FullCarton, close: true, cancellationToken);
            await CartonAsync(main, first, FullCarton, close: true, cancellationToken);

            // Open cartons: half full, full and empty.
            await CartonAsync(main, first, 32, close: false, cancellationToken);
            await CartonAsync(main, second, FullCarton, close: false, cancellationToken);
            await CartonAsync(main, second, 0, close: false, cancellationToken);
        }

        if (await ProduceAsync("D005-01", cancellationToken) is { } third)
        {
            await PalletAsync(warehouse, close: true, Full(third, 4), cancellationToken);
            await PalletAsync(warehouse, close: false, [], cancellationToken);
            await CartonAsync(warehouse, third, 12, close: false, cancellationToken);
        }

        if (await ProduceAsync("D027-01", cancellationToken) is { } fourth)
        {
            await PalletAsync(deltaFactory, close: true, Full(fourth, 3), cancellationToken);
            await CartonAsync(deltaFactory, fourth, 20, close: false, cancellationToken);
        }

        return _added;
    }

    /// <summary>Two closed pallets and six loose cartons, or null if this batch was used before.</summary>
    public async Task<DemoGoods?> PackForReceivingAsync(
        string companyName, string batchNumber, CancellationToken cancellationToken)
    {
        var before = _added;
        if (await ProduceAsync(batchNumber, cancellationToken) is not { } stock)
        {
            return null;
        }

        var main = await PlaceAsync(companyName, "Main factory", cancellationToken);
        var large = await PalletAsync(main, close: true, Full(stock, 2), cancellationToken);
        var small = await PalletAsync(main, close: true, Full(stock, 1), cancellationToken);
        var cartons = new List<LogisticUnit>();
        while (cartons.Count < 6)
        {
            cartons.Add(await CartonAsync(main, stock, FullCarton, close: true, cancellationToken));
        }

        return new DemoGoods([large, small], cartons, _added - before);
    }

    private static (Stock, int)[] Full(Stock stock, int cartons) =>
        [.. Enumerable.Repeat((stock, FullCarton), cartons)];

    private async Task<Place> PlaceAsync(string companyName, string locationName, CancellationToken cancellationToken)
    {
        var company = await db.Companies.IgnoreQueryFilters()
            .SingleAsync(saved => saved.Name == companyName, cancellationToken);
        var location = await db.Locations.IgnoreQueryFilters()
            .FirstAsync(saved => saved.CompanyId == company.Id && saved.Name == locationName, cancellationToken);
        var user = await db.Users.IgnoreQueryFilters()
            .FirstAsync(saved => saved.CompanyId == company.Id, cancellationToken);
        return new Place(company, location.Id, user.Id);
    }

    /// <summary>Starts the batch and gives every box a camera result. Null if the batch was used before.</summary>
    private async Task<Stock?> ProduceAsync(string batchNumber, CancellationToken cancellationToken)
    {
        var batch = await db.Batches.IgnoreQueryFilters().Include(saved => saved.Product)
            .FirstOrDefaultAsync(saved => saved.BatchNumber == batchNumber
                && saved.Product!.Gtin.StartsWith(DemoData.GtinStart), cancellationToken);
        if (batch is null || !batch.CanChange || batch.IsExpired(today) || batch.PlannedQuantity < 500)
        {
            return null;
        }

        batch.StartProduction(today);
        await db.SaveChangesAsync(cancellationToken);
        await db.InsertBoxesAsync(
            batch.ProductId, batch.Id, SerialNumber.CreateMany(batch.PlannedQuantity), cancellationToken);
        _added += batch.PlannedQuantity;

        var boxes = await db.Boxes.IgnoreQueryFilters()
            .Where(box => box.BatchId == batch.Id).OrderBy(box => box.Id).ToListAsync(cancellationToken);
        for (var index = 0; index < boxes.Count; index++)
        {
            boxes[index].RecordCheck(isGood: (index + 1) % BadEvery != 0, _clock);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new Stock(batch, new Queue<Box>(boxes.Where(box => box.Status is BoxStatus.Commissioned)));
    }

    private async Task<LogisticUnit> CartonAsync(
        Place place, Stock stock, int count, bool close, CancellationToken cancellationToken)
    {
        var carton = LogisticUnit.OpenCarton(
            Guid.CreateVersion7(), await SsccAsync(place, '0', cancellationToken), place.Company.Id,
            place.LocationId, Tick());
        db.LogisticUnits.Add(carton);

        var boxes = new List<Box>();
        while (boxes.Count < count)
        {
            var box = stock.Boxes.Dequeue();
            carton.AddBox(box.ProductId, box.BatchId, FullCarton);
            box.PutInCarton(carton.Id);
            boxes.Add(box);
        }

        if (close)
        {
            carton.Close(Tick());
            Record(place, carton, trace => boxes.ForEach(box => trace.AddBox(box.Id, carton.Id)));
        }

        _added++;
        await db.SaveChangesAsync(cancellationToken);
        if (close)
        {
            await db.Boxes.IgnoreQueryFilters().Where(box => box.CartonId == carton.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(box => box.Status, BoxStatus.Packed), cancellationToken);
        }

        return carton;
    }

    private async Task<LogisticUnit> PalletAsync(
        Place place, bool close, (Stock Stock, int Boxes)[] contents, CancellationToken cancellationToken)
    {
        var cartons = new List<LogisticUnit>();
        foreach (var (stock, boxes) in contents)
        {
            cartons.Add(await CartonAsync(place, stock, boxes, close: true, cancellationToken));
        }

        var pallet = LogisticUnit.OpenPallet(
            Guid.CreateVersion7(), await SsccAsync(place, '1', cancellationToken), place.Company.Id,
            place.LocationId, Tick());
        db.LogisticUnits.Add(pallet);
        cartons.ForEach(pallet.AddCarton);
        if (close)
        {
            pallet.Close(Tick());
            Record(place, pallet, trace => cartons.ForEach(carton => trace.AddUnit(carton.Id, pallet.Id)));
        }

        _added++;
        await db.SaveChangesAsync(cancellationToken);
        return pallet;
    }

    private void Record(Place place, LogisticUnit unit, Action<TraceEvent> addItems)
    {
        var trace = new TraceEvent(
            Guid.CreateVersion7(), TraceEventType.Aggregation, unit.ClosedAt!.Value, now, place.LocationId,
            place.UserId, "Demo data");
        addItems(trace);
        db.TraceEvents.Add(trace);
    }

    private async Task<string> SsccAsync(Place place, char extensionDigit, CancellationToken cancellationToken) =>
        Sscc.Create(extensionDigit, place.Company.Gs1Prefix!, await _store.NextSsccNumberAsync(cancellationToken));

    /// <summary>The work happened yesterday, a few minutes apart, so the lists have a clear order.</summary>
    private DateTimeOffset Tick() => _clock = _clock.AddMinutes(4);

    private sealed record Place(Company Company, Guid LocationId, Guid UserId);

    private sealed record Stock(Batch Batch, Queue<Box> Boxes);
}

internal sealed record DemoGoods(IReadOnlyList<LogisticUnit> Pallets, IReadOnlyList<LogisticUnit> Cartons, int AddedRows);
