namespace PharmaTrace.Domain.Catalog;

/// <summary>A medicine of one factory, for example "Demorin 250 mg, 20 tablets".</summary>
public sealed class Product
{
    public const int MaximumNameLength = 200;

    public Product(Guid id, Guid manufacturerId, string gtin, string name)
    {
        Id = id;
        ManufacturerId = manufacturerId;
        Gtin = Normalize(gtin);
        Name = Clean(name);
    }

    public Guid Id { get; private set; }

    /// <summary>The factory (a company in the Identity module).</summary>
    public Guid ManufacturerId { get; private set; }

    public string Gtin { get; private set; }

    public string Name { get; private set; }

    /// <summary>True from the first batch on, also if that batch is cancelled later.</summary>
    public bool HasBatches { get; private set; }

    /// <summary>The GTIN is printed on the boxes of a batch, so it is fixed after the first batch.</summary>
    public bool CanChangeGtinTo(string gtin) => !HasBatches || Normalize(gtin) == Gtin;

    public void Change(string gtin, string name)
    {
        if (!CanChangeGtinTo(gtin))
        {
            throw new InvalidOperationException("The GTIN cannot change after the first batch.");
        }

        Gtin = Normalize(gtin);
        Name = Clean(name);
    }

    public Batch AddBatch(Guid batchId, BatchDetails details, DateOnly today)
    {
        var batch = new Batch(batchId, Id, details, today);
        HasBatches = true;
        return batch;
    }

    private static string Normalize(string gtin) =>
        Catalog.Gtin.Normalize(gtin) ?? throw new ArgumentException("The GTIN is not valid.", nameof(gtin));

    private static string Clean(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }
}
