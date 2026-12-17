using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Identity;

internal sealed class AdministrationStore(PharmaTraceDbContext db) : IAdministrationStore
{
    public Task<Page<CompanyDto>> ListCompaniesAsync(CompanyListRequest request, CancellationToken cancellationToken)
    {
        var search = request.Search?.Trim();

        return db.Companies.AsNoTracking()
            .Where(company => string.IsNullOrEmpty(search) || company.Name.Contains(search))
            .OrderBy(company => company.Name)
            .Select(company => new CompanyDto(company.Id, company.Name, company.Type, company.IsActive))
            .ToPageAsync(request, cancellationToken);
    }

    public Task<Page<LocationDto>> ListLocationsAsync(LocationListRequest request, CancellationToken cancellationToken) =>
        db.Locations.AsNoTracking()
            .Where(location => request.CompanyId == null || location.CompanyId == request.CompanyId)
            .OrderBy(location => location.Name).ThenBy(location => location.Id)
            .Select(location => new LocationDto(location.Id, location.CompanyId, location.Gln, location.Name))
            .ToPageAsync(request, cancellationToken);

    public Task<Page<UserDto>> ListUsersAsync(UserListRequest request, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking()
            .Where(user => request.CompanyId == null || user.CompanyId == request.CompanyId)
            .OrderBy(user => user.Email)
            .Select(user => new UserDto(
                user.Id, user.CompanyId, user.Email, user.Role, user.IsActive, user.MustChangePassword))
            .ToPageAsync(request, cancellationToken);

    public Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Companies.SingleOrDefaultAsync(company => company.Id == companyId, cancellationToken);

    public Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public void Add(Company company) => db.Companies.Add(company);

    public void Add(Location location) => db.Locations.Add(location);

    public void Add(User user) => db.Users.Add(user);

    public void Add(AuditLog entry) => db.AuditLogs.Add(entry);

    public async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsDuplicate(exception))
        {
            return false;
        }
    }

    // SQL Server errors for a value that already exists in a unique index.
    private static bool IsDuplicate(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
