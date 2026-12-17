namespace PharmaTrace.Domain.Identity;

public enum CompanyType
{
    Factory = 1,
    Distributor = 2,
    Pharmacy = 3,
}

/// <summary>A company is never deleted, because old trace events point to it.</summary>
public sealed class Company
{
    public Company(Guid id, string name, CompanyType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Id = id;
        Name = name.Trim();
        Type = type;
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public CompanyType Type { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>The type of the company decides what its users do.</summary>
    public Role RoleOfUsers => Type switch
    {
        CompanyType.Factory => Role.FactoryOperator,
        CompanyType.Distributor => Role.DistributorUser,
        CompanyType.Pharmacy => Role.PharmacyUser,
        _ => throw new InvalidOperationException($"Unknown company type {Type}."),
    };

    public void SetActive(bool isActive) => IsActive = isActive;
}
