using System.Security.Cryptography;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Application.Identity;

/// <summary>Everything the Admin changes. Each change also saves one audit row, in the same transaction.</summary>
public sealed class AdministrationService(
    IAdministrationStore store,
    IIdentityStore identity,
    IPasswords passwords,
    IAuditTrail audit,
    ICurrentUser currentUser,
    TimeProvider time)
{
    public async Task<AdministrationResult<CompanyDto>> CreateCompanyAsync(
        CreateCompanyRequest request, CancellationToken cancellationToken)
    {
        var company = new Company(Guid.CreateVersion7(), request.Name, request.Type);
        store.Add(company);

        return await SaveAsync("CompanyCreated", company.Id, ToDto(company), cancellationToken);
    }

    public async Task<AdministrationResult<CompanyDto>> SetCompanyActiveAsync(
        Guid companyId, bool isActive, CancellationToken cancellationToken)
    {
        var company = await store.FindCompanyAsync(companyId, cancellationToken);
        if (company is null)
        {
            return new(AdministrationStatus.NotFound);
        }

        company.SetActive(isActive);
        return await SaveAsync(
            isActive ? "CompanyActivated" : "CompanyDeactivated", company.Id, ToDto(company), cancellationToken);
    }

    public async Task<AdministrationResult<CompanyDto>> SetGs1PrefixAsync(
        Guid companyId, string prefix, CancellationToken cancellationToken)
    {
        var company = await store.FindCompanyAsync(companyId, cancellationToken);
        if (company is not { Type: CompanyType.Factory })
        {
            return new(company is null ? AdministrationStatus.NotFound : AdministrationStatus.NotAFactory);
        }

        company.SetGs1Prefix(prefix);
        return await SaveAsync("Gs1PrefixChanged", company.Id, ToDto(company), cancellationToken);
    }

    public async Task<AdministrationResult<LocationDto>> CreateLocationAsync(
        CreateLocationRequest request, CancellationToken cancellationToken)
    {
        var company = await store.FindCompanyAsync(request.CompanyId, cancellationToken);
        if (company is not { IsActive: true })
        {
            return new(company is null ? AdministrationStatus.NotFound : AdministrationStatus.CompanyNotActive);
        }

        var location = new Location(Guid.CreateVersion7(), company.Id, request.Gln, request.Name);
        store.Add(location);

        var dto = new LocationDto(location.Id, location.CompanyId, location.Gln, location.Name);
        return await SaveAsync("LocationCreated", location.Id, dto, cancellationToken);
    }

    public async Task<AdministrationResult<TemporaryPasswordDto>> CreateUserAsync(
        CreateUserRequest request, CancellationToken cancellationToken)
    {
        var company = await store.FindCompanyAsync(request.CompanyId, cancellationToken);
        if (company is not { IsActive: true })
        {
            return new(company is null ? AdministrationStatus.NotFound : AdministrationStatus.CompanyNotActive);
        }

        var password = NewTemporaryPassword();
        var user = User.CreateForCompany(Guid.CreateVersion7(), request.Email, passwords.Hash(password), company);
        store.Add(user);

        return await SaveAsync(
            "UserCreated", user.Id, new TemporaryPasswordDto(user.Id, user.Email, password), cancellationToken);
    }

    public async Task<AdministrationResult<UserDto>> SetUserActiveAsync(
        Guid userId, bool isActive, CancellationToken cancellationToken)
    {
        // The Admin cannot lock themselves out.
        if (userId == currentUser.Id)
        {
            return new(AdministrationStatus.NotAllowed);
        }

        var user = await store.FindUserAsync(userId, cancellationToken);
        if (user is null)
        {
            return new(AdministrationStatus.NotFound);
        }

        user.SetActive(isActive);
        var result = await SaveAsync(
            isActive ? "UserActivated" : "UserDeactivated", user.Id, ToDto(user), cancellationToken);

        if (!isActive)
        {
            await identity.RevokeAllRefreshTokensAsync(user.Id, time.GetUtcNow(), cancellationToken);
        }

        return result;
    }

    public async Task<AdministrationResult<TemporaryPasswordDto>> ResetPasswordAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        // The Admin changes their own password on the password screen, with the current one.
        if (userId == currentUser.Id)
        {
            return new(AdministrationStatus.NotAllowed);
        }

        var user = await store.FindUserAsync(userId, cancellationToken);
        if (user is null)
        {
            return new(AdministrationStatus.NotFound);
        }

        var password = NewTemporaryPassword();
        user.GiveTemporaryPassword(passwords.Hash(password));
        var result = await SaveAsync(
            "PasswordReset", user.Id, new TemporaryPasswordDto(user.Id, user.Email, password), cancellationToken);

        await identity.RevokeAllRefreshTokensAsync(user.Id, time.GetUtcNow(), cancellationToken);
        return result;
    }

    private async Task<AdministrationResult<T>> SaveAsync<T>(
        string action, Guid targetId, T value, CancellationToken cancellationToken)
    {
        audit.Record(action, targetId);

        return await store.SaveAsync(cancellationToken) is SaveStatus.Saved
            ? new(AdministrationStatus.Done, value)
            : new(AdministrationStatus.AlreadyExists);
    }

    /// <summary>For example "k7mp-x2qd-9htw-c4nr". It has no letters that look alike, such as l and 1.</summary>
    private static string NewTemporaryPassword() =>
        string.Join('-', Enumerable.Range(0, 4)
            .Select(_ => RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 4)));

    private static CompanyDto ToDto(Company company) =>
        new(company.Id, company.Name, company.Type, company.IsActive, company.Gs1Prefix);

    private static UserDto ToDto(User user) =>
        new(user.Id, user.CompanyId, user.Email, user.Role, user.IsActive, user.MustChangePassword);
}
