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

    /// <summary>
    /// The number that GS1 gives a company, for example 9506020. It starts the codes of its cartons
    /// and pallets (SSCC). Only a factory has one.
    /// </summary>
    public string? Gs1Prefix { get; private set; }

    /// <summary>The type of the company decides what its users do.</summary>
    public Role RoleOfUsers => Type switch
    {
        CompanyType.Factory => Role.FactoryOperator,
        CompanyType.Distributor => Role.DistributorUser,
        CompanyType.Pharmacy => Role.PharmacyUser,
        _ => throw new InvalidOperationException($"Unknown company type {Type}."),
    };

    /// <summary>The next step of the journey. A company sends only there, and between its own locations.</summary>
    public static CompanyType? SendsTo(CompanyType type) => type switch
    {
        CompanyType.Factory => CompanyType.Distributor,
        CompanyType.Distributor => CompanyType.Pharmacy,
        _ => null,
    };

    public void SetActive(bool isActive) => IsActive = isActive;

    /// <summary>7 to 10 digits. A shorter prefix leaves more numbers for the company's own codes.</summary>
    public static bool IsValidGs1Prefix(string? prefix) =>
        prefix is { Length: >= 7 and <= 10 } && prefix.All(char.IsAsciiDigit);

    public void SetGs1Prefix(string prefix)
    {
        if (Type is not CompanyType.Factory)
        {
            throw new InvalidOperationException("Only a factory has a GS1 prefix.");
        }

        if (!IsValidGs1Prefix(prefix))
        {
            throw new ArgumentException("A GS1 prefix has 7 to 10 digits.", nameof(prefix));
        }

        Gs1Prefix = prefix;
    }
}
