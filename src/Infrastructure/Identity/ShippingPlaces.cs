using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Identity;

/// <summary>
/// The only place where a user sees other companies. The queries skip the company filter, so they
/// return only a name and a location code, and only of places that the rule allows.
/// </summary>
internal sealed class ShippingPlaces(PharmaTraceDbContext db, ICurrentUser currentUser) : IShippingPlaces
{
    public async Task<Page<DestinationDto>> ListDestinationsAsync(
        DestinationListRequest request, CancellationToken cancellationToken)
    {
        var search = request.Search?.Trim();
        var allowed = await AllowedAsync(cancellationToken);
        var query =
            from location in allowed
            join company in db.Companies.IgnoreQueryFilters() on location.CompanyId equals company.Id
            where string.IsNullOrEmpty(search) || company.Name.Contains(search)
                || location.Name.Contains(search) || location.Gln.Contains(search)
            orderby company.Name, location.Name, location.Id
            select new DestinationDto(location.Id, company.Name, location.Name, location.Gln);
        return await query.ToPageAsync(request, cancellationToken);
    }

    public async Task<Guid?> FindDestinationCompanyAsync(Guid locationId, CancellationToken cancellationToken) =>
        await (await AllowedAsync(cancellationToken))
            .Where(location => location.Id == locationId)
            .Select(location => (Guid?)location.CompanyId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, PlaceDto>> GetAsync(
        IReadOnlyCollection<Guid> locationIds, CancellationToken cancellationToken)
    {
        var query =
            from location in db.Locations.IgnoreQueryFilters()
            join company in db.Companies.IgnoreQueryFilters() on location.CompanyId equals company.Id
            where locationIds.Contains(location.Id)
            select new { location.Id, Company = company.Name, location.Name };
        return await query.ToDictionaryAsync(
            row => row.Id, row => new PlaceDto(row.Company, row.Name), cancellationToken);
    }

    /// <summary>The own locations, and the locations of active companies of the next step.</summary>
    private async Task<IQueryable<Location>> AllowedAsync(CancellationToken cancellationToken)
    {
        var own = currentUser.CompanyId ?? Guid.Empty;
        var type = await db.Companies.Where(company => company.Id == own)
            .Select(company => (CompanyType?)company.Type).SingleOrDefaultAsync(cancellationToken);
        var next = type is { } known ? Company.SendsTo(known) : null;

        return db.Locations.IgnoreQueryFilters().Where(location => location.CompanyId == own
            || db.Companies.IgnoreQueryFilters().Any(company =>
                company.Id == location.CompanyId && company.IsActive && company.Type == next));
    }
}
