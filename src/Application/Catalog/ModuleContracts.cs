namespace PharmaTrace.Application.Catalog;

// What the other modules may use from Catalog. They never read its tables.

public interface IBatchProduction
{
    /// <summary>Makes the batch Active. It is saved together with the next change, or not at all.</summary>
    Task<CatalogResult<BatchDto>> StartAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>Returns null if the batch does not exist or belongs to another factory.</summary>
    Task<BatchDetailsDto?> FindAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>The product of the current user's factory with this GTIN, or null.</summary>
    Task<Guid?> FindProductIdAsync(string gtin, CancellationToken cancellationToken);

    /// <summary>The company that makes the product. It also works without a current user.</summary>
    Task<Guid?> FindFactoryAsync(Guid productId, CancellationToken cancellationToken);
}

public interface IBatchExpiry
{
    /// <summary>The numbers of the batches that are expired today. It also finds batches of other companies.</summary>
    Task<IReadOnlyList<string>> ListExpiredAsync(
        IReadOnlyCollection<Guid> batchIds, CancellationToken cancellationToken);
}
