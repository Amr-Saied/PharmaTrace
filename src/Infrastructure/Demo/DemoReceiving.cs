using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Logistics;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Domain.Logistics;
using PharmaTrace.Domain.Packing;
using PharmaTrace.Domain.Tracing;
using PharmaTrace.Infrastructure.Logistics;
using PharmaTrace.Infrastructure.Messaging;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Demo;

/// <summary>
/// Shipments that arrived: one complete, one with a missing carton and a wrong one, and one that
/// waits for its scans. One carton already travels on to a pharmacy. They use their own batch, so a
/// second run adds nothing.
/// </summary>
internal sealed class DemoReceiving(PharmaTraceDbContext db, TimeProvider time)
{
    private readonly DateTimeOffset _now = time.GetUtcNow();
    private readonly Outbox _outbox = new(db, time);
    private int _added;

    public async Task<int> AddAsync(DemoPacking packing, string nile, CancellationToken cancellationToken)
    {
        if (await packing.PackForReceivingAsync(nile, "D007-01", cancellationToken) is not { } goods)
        {
            return 0;
        }

        _added = goods.AddedRows;

        var main = await LocationAsync("Main factory", cancellationToken);
        var cairo = await LocationAsync("Cairo store", cancellationToken);
        var giza = await LocationAsync("Giza store", cancellationToken);
        var shop = await LocationAsync("Nasr City shop", cancellationToken);

        // One carton is missing, and a carton of somebody else was on the truck.
        LogisticUnit[] first = [goods.Pallets[0], goods.Cartons[0], goods.Cartons[1]];
        var differences = await SendAsync(main, cairo, _now.AddHours(-20), first, cancellationToken);
        await ReceiveAsync(differences, first[..2], _now.AddHours(-16), "095060300000009996", cancellationToken);

        LogisticUnit[] second = [goods.Cartons[2], goods.Cartons[3]];
        var complete = await SendAsync(main, giza, _now.AddHours(-18), second, cancellationToken);
        await ReceiveAsync(complete, second, _now.AddHours(-15), null, cancellationToken);
        await SendAsync(giza, shop, _now.AddHours(-6), second[..1], cancellationToken);

        await SendAsync(
            main, cairo, _now.AddHours(-3), [goods.Pallets[1], goods.Cartons[4], goods.Cartons[5]], cancellationToken);
        return _added;
    }

    private async Task<Shipment> SendAsync(
        Location from, Location to, DateTimeOffset createdAt, LogisticUnit[] units,
        CancellationToken cancellationToken)
    {
        var number = await db.NextNumberAsync(ShipmentConfiguration.NumberSequence, cancellationToken);
        var shipment = new Shipment(
            Guid.CreateVersion7(), number, from.CompanyId, from.Id, to.CompanyId, to.Id, createdAt);
        db.Shipments.Add(shipment);
        foreach (var unit in units)
        {
            unit.Reserve(shipment.Id);
            db.ShipmentUnits.Add(shipment.Add(unit.Id, unit.Type is UnitType.Pallet, createdAt.AddMinutes(5)));
        }

        var sentAt = createdAt.AddMinutes(20);
        shipment.Ship(sentAt);
        Array.ForEach(units, unit => unit.Ship(shipment.Id));
        await SaveAsync(shipment, TraceEventType.Shipping, NoticeType.OnTheWay, from, sentAt, units, cancellationToken);
        _added++;
        return shipment;
    }

    private async Task ReceiveAsync(
        Shipment shipment, LogisticUnit[] arrived, DateTimeOffset at, string? extraSscc,
        CancellationToken cancellationToken)
    {
        var rows = await db.ShipmentUnits.IgnoreQueryFilters()
            .Where(row => row.ShipmentId == shipment.Id).ToListAsync(cancellationToken);
        foreach (var unit in arrived)
        {
            var row = rows.Single(saved => saved.UnitId == unit.Id);
            shipment.Arrive(row, unit.Type is UnitType.Pallet, at.AddMinutes(-5));
            row.Release();
            unit.Receive(shipment.Id, shipment.ToCompanyId, shipment.ToLocationId);
        }

        if (extraSscc is not null)
        {
            var user = await UserAsync(shipment.ToCompanyId, cancellationToken);
            db.ShipmentExtras.Add(new ShipmentExtra(shipment.Id, extraSscc, at.AddMinutes(-4), user));
        }

        shipment.Receive(at);
        var to = await db.Locations.IgnoreQueryFilters()
            .SingleAsync(location => location.Id == shipment.ToLocationId, cancellationToken);
        var news = shipment.IsComplete ? NoticeType.Received : NoticeType.ReceivedWithDifferences;
        await SaveAsync(shipment, TraceEventType.Receiving, news, to, at, arrived, cancellationToken);
    }

    /// <summary>The same three things as in the app: the change, its trace event and its message.</summary>
    private async Task SaveAsync(
        Shipment shipment, TraceEventType type, NoticeType news, Location place, DateTimeOffset at,
        LogisticUnit[] units, CancellationToken cancellationToken)
    {
        var trace = new TraceEvent(
            Guid.CreateVersion7(), type, at, _now, place.Id, await UserAsync(place.CompanyId, cancellationToken),
            "Demo data");
        Array.ForEach(units, unit => trace.AddUnit(unit.Id, null));
        db.TraceEvents.Add(trace);
        _outbox.Add(ShipmentNews.Queue, ShipmentNews.For(shipment, news, at));
        await db.SaveChangesAsync(cancellationToken);
    }

    private Task<Guid> UserAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Users.IgnoreQueryFilters().Where(user => user.CompanyId == companyId)
            .Select(user => user.Id).FirstAsync(cancellationToken);

    /// <summary>The demo locations have the GS1 prefix for examples, so it is never a real place.</summary>
    private Task<Location> LocationAsync(string name, CancellationToken cancellationToken) =>
        db.Locations.IgnoreQueryFilters()
            .FirstAsync(location => location.Name == name && location.Gln.StartsWith("950601"), cancellationToken);
}
