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

internal sealed class AuditTrail(PharmaTraceDbContext db, ICurrentUser currentUser, TimeProvider time) : IAuditTrail
{
    public void Record(string action, Guid targetId)
    {
        var userId = currentUser.Id ?? throw new InvalidOperationException("This action needs a login.");
        db.AuditLogs.Add(new AuditLog(Guid.CreateVersion7(), userId, action, targetId, time.GetUtcNow()));
    }
}
