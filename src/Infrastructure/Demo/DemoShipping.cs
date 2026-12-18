using Microsoft.EntityFrameworkCore;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Domain.Logistics;
using PharmaTrace.Domain.Packing;
using PharmaTrace.Domain.Tracing;
using PharmaTrace.Infrastructure.Logistics;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Demo;

/// <summary>
/// Shipments in every state: one on the way, one draft and one cancelled for Nile Pharma, and one on
/// the way for Delta Medical. A factory that already has a shipment stays as it is.
/// </summary>
internal sealed class DemoShipping(PharmaTraceDbContext db, DateTimeOffset now)
{
    private int _added;

    public async Task<int> AddAsync(string nile, string delta, CancellationToken cancellationToken)
    {
        if (await FirstTimeAsync(nile, cancellationToken) is { } nileId)
        {
            var main = await LocationAsync(nile, "Main factory", cancellationToken);
            var warehouse = await LocationAsync(nile, "Factory warehouse", cancellationToken);
            var cairo = await LocationAsync("Cairo Distribution", "Cairo store", cancellationToken);
            var alexandria = await LocationAsync("Alexandria Distribution", "Alexandria store", cancellationToken);

            var sent = await PrepareAsync(warehouse, cairo, now.AddHours(-5), 1, 0, cancellationToken);
            await SendAsync(sent, nileId, cancellationToken);
            (await PrepareAsync(warehouse, main, now.AddHours(-4), 0, 0, cancellationToken))
                .Cancel(now.AddHours(-3));
            await PrepareAsync(main, alexandria, now.AddHours(-1), 1, 1, cancellationToken);
        }

        if (await FirstTimeAsync(delta, cancellationToken) is { } deltaId)
        {
            var factory = await LocationAsync(delta, "Delta factory", cancellationToken);
            var giza = await LocationAsync("Cairo Distribution", "Giza store", cancellationToken);
            var sent = await PrepareAsync(factory, giza, now.AddHours(-2), 1, 0, cancellationToken);
            await SendAsync(sent, deltaId, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return _added;
    }

    /// <summary>The company, or null if it already has a shipment.</summary>
    private async Task<Guid?> FirstTimeAsync(string companyName, CancellationToken cancellationToken)
    {
        var id = await db.Companies.IgnoreQueryFilters().Where(company => company.Name == companyName)
            .Select(company => company.Id).SingleAsync(cancellationToken);
        return await db.Shipments.IgnoreQueryFilters()
            .AnyAsync(shipment => shipment.FromCompanyId == id, cancellationToken) ? null : id;
    }

    private async Task<Location> LocationAsync(string companyName, string name, CancellationToken cancellationToken) =>
        await db.Locations.IgnoreQueryFilters().FirstAsync(location => location.Name == name
            && db.Companies.IgnoreQueryFilters().Any(company =>
                company.Id == location.CompanyId && company.Name == companyName), cancellationToken);

    private async Task<Shipment> PrepareAsync(
        Location from, Location to, DateTimeOffset createdAt, int pallets, int cartons,
        CancellationToken cancellationToken)
    {
        var number = await db.NextNumberAsync(ShipmentConfiguration.NumberSequence, cancellationToken);
        var shipment = new Shipment(
            Guid.CreateVersion7(), number, from.CompanyId, from.Id, to.CompanyId, to.Id, createdAt);
        db.Shipments.Add(shipment);

        foreach (var (type, count) in new[] { (UnitType.Pallet, pallets), (UnitType.Carton, cartons) })
        {
            // A person may have used some of the demo units already. Then the shipment gets fewer.
            var units = await db.LogisticUnits.IgnoreQueryFilters()
                .Where(unit => unit.Type == type && unit.LocationId == from.Id && unit.Status == UnitStatus.Closed
                    && unit.ParentId == null && unit.ShipmentId == null)
                .OrderBy(unit => unit.Sscc).Take(count).ToListAsync(cancellationToken);
            foreach (var unit in units)
            {
                unit.Reserve(shipment.Id);
                db.ShipmentUnits.Add(shipment.Add(unit.Id, type is UnitType.Pallet, createdAt.AddMinutes(5)));
            }
        }

        _added++;
        await db.SaveChangesAsync(cancellationToken);
        return shipment;
    }

    private async Task SendAsync(Shipment shipment, Guid companyId, CancellationToken cancellationToken)
    {
        if (!shipment.CanShip)
        {
            return;
        }

        var sentAt = shipment.CreatedAt.AddMinutes(20);
        var user = await db.Users.IgnoreQueryFilters().FirstAsync(saved => saved.CompanyId == companyId, cancellationToken);
        var trace = new TraceEvent(
            Guid.CreateVersion7(), TraceEventType.Shipping, sentAt, now, shipment.FromLocationId, user.Id, "Demo data");

        shipment.Ship(sentAt);
        foreach (var unit in await db.LogisticUnits.IgnoreQueryFilters()
            .Where(unit => unit.ShipmentId == shipment.Id).ToListAsync(cancellationToken))
        {
            unit.Ship(shipment.Id);
            trace.AddUnit(unit.Id, null);
        }

        db.TraceEvents.Add(trace);
        await db.SaveChangesAsync(cancellationToken);
    }
}
