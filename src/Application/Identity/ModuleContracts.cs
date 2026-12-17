namespace PharmaTrace.Application.Identity;

// What the other modules may use from Identity. They never read its tables.

public interface ICompanyNames
{
    Task<IReadOnlyDictionary<Guid, string>> GetAsync(
        IEnumerable<Guid> companyIds, CancellationToken cancellationToken);
}

/// <summary>Who did what. The entry is saved together with the next change, or not at all.</summary>
public interface IAuditTrail
{
    void Record(string action, Guid targetId);
}
