namespace PharmaTrace.Domain.Identity;

public sealed class Location
{
    public Location(Guid id, Guid companyId, string gln, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Identity.Gln.IsValid(gln))
        {
            throw new ArgumentException("The GLN is not valid.", nameof(gln));
        }

        Id = id;
        CompanyId = companyId;
        Gln = gln;
        Name = name.Trim();
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Gln { get; private set; }

    public string Name { get; private set; }
}
