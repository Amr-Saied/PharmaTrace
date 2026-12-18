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
