using PharmaTrace.Application.Common;

namespace PharmaTrace.Application.Identity;

// What the other modules may use from Identity. They never read its tables.

public interface ICompanyNames
{
    Task<IReadOnlyDictionary<Guid, string>> GetAsync(
        IEnumerable<Guid> companyIds, CancellationToken cancellationToken);
}

/// <summary>Only the companies and locations that the current user may see.</summary>
public interface ICompanyDirectory
{
    Task<string?> FindGs1PrefixAsync(Guid companyId, CancellationToken cancellationToken);

    Task<LocationDto?> FindLocationAsync(Guid locationId, CancellationToken cancellationToken);
}

/// <summary>Who did what. The entry is saved together with the next change, or not at all.</summary>
public interface IAuditTrail
{
    void Record(string action, Guid targetId);
}

public sealed record PlaceDto(string CompanyName, string LocationName);

public sealed record DestinationDto(Guid LocationId, string CompanyName, string LocationName, string Gln);

public sealed record DestinationListRequest(string? Search, int Page = 1, int PageSize = 20) : IPageRequest;

/// <summary>Where the company of the current user may send: the next step, and its own locations.</summary>
public interface IShippingPlaces
{
    Task<Page<DestinationDto>> ListDestinationsAsync(
        DestinationListRequest request, CancellationToken cancellationToken);

    /// <summary>The company of this location, or null if the current user may not send there.</summary>
    Task<Guid?> FindDestinationCompanyAsync(Guid locationId, CancellationToken cancellationToken);

    /// <summary>
    /// The names of locations, also of other companies. Use it only for locations of a shipment
    /// that the user may see.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, PlaceDto>> GetAsync(
        IReadOnlyCollection<Guid> locationIds, CancellationToken cancellationToken);
}
