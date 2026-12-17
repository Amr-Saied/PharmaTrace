using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Application.Identity;

public sealed record CompanyDto(Guid Id, string Name, CompanyType Type, bool IsActive);

public sealed record LocationDto(Guid Id, Guid CompanyId, string Gln, string Name);

public sealed record UserDto(Guid Id, Guid? CompanyId, string Email, Role Role, bool IsActive, bool MustChangePassword);

/// <summary>The temporary password is shown only in this answer. The database has only its hash.</summary>
public sealed record TemporaryPasswordDto(Guid UserId, string Email, string TemporaryPassword);

public sealed record CreateCompanyRequest(string Name, CompanyType Type);

public sealed record CreateLocationRequest(Guid CompanyId, string Gln, string Name);

public sealed record CreateUserRequest(Guid CompanyId, string Email);

public sealed record SetActiveRequest(bool IsActive);

public sealed record CompanyListRequest(string? Search, int Page = 1, int PageSize = 20) : IPageRequest;

public sealed record LocationListRequest(Guid? CompanyId, int Page = 1, int PageSize = 20) : IPageRequest;

public sealed record UserListRequest(Guid? CompanyId, int Page = 1, int PageSize = 20) : IPageRequest;

public enum AdministrationStatus
{
    Done,
    NotFound,
    AlreadyExists,
    CompanyNotActive,
    NotAllowed,
}

public sealed record AdministrationResult<T>(AdministrationStatus Status, T? Value = default);

/// <summary>
/// Every read here is limited to the company of the current user. The Admin sees all companies.
/// </summary>
public interface IAdministrationStore
{
    Task<Page<CompanyDto>> ListCompaniesAsync(CompanyListRequest request, CancellationToken cancellationToken);

    Task<Page<LocationDto>> ListLocationsAsync(LocationListRequest request, CancellationToken cancellationToken);

    Task<Page<UserDto>> ListUsersAsync(UserListRequest request, CancellationToken cancellationToken);

    Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken);

    Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken);

    void Add(Company company);

    void Add(Location location);

    void Add(User user);

    void Add(AuditLog entry);

    /// <summary>Saves all changes together. Returns false if a unique value already exists.</summary>
    Task<bool> SaveAsync(CancellationToken cancellationToken);
}
