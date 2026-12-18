using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Catalog;

namespace PharmaTrace.Application.Catalog;

public sealed record ProductDto(
    Guid Id, string Gtin, string Name, int BoxesPerCarton, Guid ManufacturerId, string? ManufacturerName,
    bool HasBatches);

public sealed record BatchDto(
    Guid Id, Guid ProductId, string BatchNumber, DateOnly ExpiryDate, int PlannedQuantity, BatchStatus Status);

/// <summary>One batch with what is printed on its boxes.</summary>
public sealed record BatchDetailsDto(
    Guid Id, Guid ProductId, string ProductName, string Gtin, int BoxesPerCarton,
    string BatchNumber, DateOnly ExpiryDate, int PlannedQuantity, BatchStatus Status);

public sealed record SaveProductRequest(string Gtin, string Name, int BoxesPerCarton);

public interface IBatchDetailsRequest
{
    string BatchNumber { get; }

    DateOnly ExpiryDate { get; }

    int PlannedQuantity { get; }
}

public sealed record CreateBatchRequest(Guid ProductId, string BatchNumber, DateOnly ExpiryDate, int PlannedQuantity)
    : IBatchDetailsRequest;

public sealed record ChangeBatchRequest(string BatchNumber, DateOnly ExpiryDate, int PlannedQuantity)
    : IBatchDetailsRequest;

public sealed record ProductListRequest(string? Search, Guid? ManufacturerId, int Page = 1, int PageSize = 20)
    : IPageRequest;

public enum BatchSort
{
    ExpiryFirst,
    ExpiryLast,
    BatchNumber,
}

public sealed record BatchListRequest(
    Guid? ProductId, BatchStatus? Status, BatchSort Sort = BatchSort.ExpiryFirst, int Page = 1, int PageSize = 20)
    : IPageRequest;

public enum CatalogStatus
{
    Done,
    NotFound,
    AlreadyExists,
    ChangedByAnother,
    GtinIsFixed,
    BatchIsFixed,
    BatchIsExpired,
    SerialExists,
}

public sealed record CatalogResult<T>(CatalogStatus Status, T? Value = default);

/// <summary>Every read is limited to the products of the current user's factory. The Admin sees all.</summary>
public interface ICatalogStore
{
    /// <summary>The manufacturer name is not filled here, because it belongs to the Identity module.</summary>
    Task<Page<ProductDto>> ListProductsAsync(ProductListRequest request, CancellationToken cancellationToken);

    Task<Page<BatchDto>> ListBatchesAsync(BatchListRequest request, CancellationToken cancellationToken);

    Task<Product?> FindProductAsync(Guid productId, CancellationToken cancellationToken);

    Task<Batch?> FindBatchAsync(Guid batchId, CancellationToken cancellationToken);

    Task<BatchDetailsDto?> FindBatchDetailsAsync(Guid batchId, CancellationToken cancellationToken);

    Task<Guid?> FindFactoryAsync(Guid productId, CancellationToken cancellationToken);

    Task<Guid?> FindProductIdAsync(string gtin, CancellationToken cancellationToken);

    void Add(Product product);

    void Add(Batch batch);

    Task<SaveStatus> SaveAsync(CancellationToken cancellationToken);
}
