using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Identity;

internal sealed class CompanyNames(PharmaTraceDbContext db) : ICompanyNames
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetAsync(
        IEnumerable<Guid> companyIds, CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking()
            .Where(company => companyIds.Contains(company.Id))
            .ToDictionaryAsync(company => company.Id, company => company.Name, cancellationToken);
}

internal sealed class CompanyDirectory(PharmaTraceDbContext db) : ICompanyDirectory
{
    public Task<string?> FindGs1PrefixAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Companies.AsNoTracking()
            .Where(company => company.Id == companyId)
            .Select(company => company.Gs1Prefix)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<LocationDto?> FindLocationAsync(Guid locationId, CancellationToken cancellationToken) =>
        db.Locations.AsNoTracking()
            .Where(location => location.Id == locationId)
            .Select(location => new LocationDto(location.Id, location.CompanyId, location.Gln, location.Name))
            .SingleOrDefaultAsync(cancellationToken);
}

internal sealed class AuditTrail(PharmaTraceDbContext db, ICurrentUser currentUser, TimeProvider time) : IAuditTrail
{
    public void Record(string action, Guid targetId)
    {
        var userId = currentUser.Id ?? throw new InvalidOperationException("This action needs a login.");
        db.AuditLogs.Add(new AuditLog(Guid.CreateVersion7(), userId, action, targetId, time.GetUtcNow()));
    }
}
