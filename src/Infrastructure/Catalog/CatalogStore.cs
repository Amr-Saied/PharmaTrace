using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Catalog;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Catalog;

internal sealed class CatalogStore(PharmaTraceDbContext db) : ICatalogStore
{
    public Task<Page<ProductDto>> ListProductsAsync(ProductListRequest request, CancellationToken cancellationToken)
    {
        var search = request.Search?.Trim();

        return db.Products.AsNoTracking()
            .Where(product => request.ManufacturerId == null || product.ManufacturerId == request.ManufacturerId)
            .Where(product => string.IsNullOrEmpty(search)
                || product.Name.Contains(search) || product.Gtin.Contains(search))
            .OrderBy(product => product.Name).ThenBy(product => product.Id)
            .Select(product => new ProductDto(
                product.Id, product.Gtin, product.Name, product.BoxesPerCarton, product.ManufacturerId, null,
                product.HasBatches))
            .ToPageAsync(request, cancellationToken);
    }

    public Task<Page<BatchDto>> ListBatchesAsync(BatchListRequest request, CancellationToken cancellationToken)
    {
        var batches = db.Batches.AsNoTracking()
            .Where(batch => request.ProductId == null || batch.ProductId == request.ProductId)
            .Where(batch => request.Status == null || batch.Status == request.Status);

        var sorted = request.Sort switch
        {
            BatchSort.BatchNumber => batches.OrderBy(batch => batch.BatchNumber),
            BatchSort.ExpiryLast => batches.OrderByDescending(batch => batch.ExpiryDate),
            _ => batches.OrderBy(batch => batch.ExpiryDate),
        };

        return sorted.ThenBy(batch => batch.Id)
            .Select(batch => new BatchDto(
                batch.Id, batch.ProductId, batch.BatchNumber, batch.ExpiryDate, batch.PlannedQuantity, batch.Status))
            .ToPageAsync(request, cancellationToken);
    }

    public Task<Product?> FindProductAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.SingleOrDefaultAsync(product => product.Id == productId, cancellationToken);

    public Task<Batch?> FindBatchAsync(Guid batchId, CancellationToken cancellationToken) =>
        db.Batches.SingleOrDefaultAsync(batch => batch.Id == batchId, cancellationToken);

    public Task<BatchDetailsDto?> FindBatchDetailsAsync(Guid batchId, CancellationToken cancellationToken) =>
        db.Batches.AsNoTracking()
            .Where(batch => batch.Id == batchId)
            .Select(batch => new BatchDetailsDto(
                batch.Id, batch.ProductId, batch.Product!.Name, batch.Product.Gtin, batch.Product.BoxesPerCarton,
                batch.BatchNumber, batch.ExpiryDate, batch.PlannedQuantity, batch.Status))
            .SingleOrDefaultAsync(cancellationToken);

    // No company filter: the background work that asks this has no user. Nobody outside sees the answer.
    public Task<Guid?> FindFactoryAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.IgnoreQueryFilters()
            .Where(product => product.Id == productId)
            .Select(product => (Guid?)product.ManufacturerId)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Guid?> FindProductIdAsync(string gtin, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking()
            .Where(product => product.Gtin == gtin)
            .Select(product => (Guid?)product.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public void Add(Product product) => db.Products.Add(product);

    public void Add(Batch batch) => db.Batches.Add(batch);

    public Task<SaveStatus> SaveAsync(CancellationToken cancellationToken) => db.TrySaveAsync(cancellationToken);
}
