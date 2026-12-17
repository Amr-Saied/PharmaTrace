namespace PharmaTrace.Domain.Identity;

/// <summary>A user is never deleted, because old trace events say who did each step.</summary>
public sealed class User
{
    private User(Guid id, string email, string passwordHash, Role role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        Id = id;
        Email = email.Trim();
        PasswordHash = passwordHash;
        Role = role;
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; }

    public string PasswordHash { get; private set; }

    public Role Role { get; private set; }

    /// <summary>Null only for the Admin, who manages all companies.</summary>
    public Guid? CompanyId { get; private set; }

    public Company? Company { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>True while the user has a temporary password that the Admin has seen.</summary>
    public bool MustChangePassword { get; private set; }

    /// <summary>The Company must be loaded. If it is not, the answer is no.</summary>
    public bool CanSignIn => IsActive && (CompanyId is null || Company is { IsActive: true });

    public static User CreateAdmin(Guid id, string email, string passwordHash) =>
        new(id, email, passwordHash, Role.Admin);

    public static User CreateForCompany(Guid id, string email, string temporaryPasswordHash, Company company) =>
        new(id, email, temporaryPasswordHash, company.RoleOfUsers)
        {
            CompanyId = company.Id,
            MustChangePassword = true,
        };

    public void SetActive(bool isActive) => IsActive = isActive;

    public void GiveTemporaryPassword(string passwordHash)
    {
        PasswordHash = passwordHash;
        MustChangePassword = true;
    }

    public void ChangePassword(string passwordHash)
    {
        PasswordHash = passwordHash;
        MustChangePassword = false;
    }
}
