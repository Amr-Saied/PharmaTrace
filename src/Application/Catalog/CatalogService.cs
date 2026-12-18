using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Catalog;

namespace PharmaTrace.Application.Catalog;

/// <summary>Products and batches of a factory. Each change also saves one audit row.</summary>
public sealed class CatalogService(
    ICatalogStore store, ICompanyNames companies, IAuditTrail audit, ICurrentUser currentUser, TimeProvider time)
    : IBatchProduction
{
    public async Task<Page<ProductDto>> ListProductsAsync(
        ProductListRequest request, CancellationToken cancellationToken)
    {
        var page = await store.ListProductsAsync(request, cancellationToken);
        var names = await companies.GetAsync(
            page.Items.Select(product => product.ManufacturerId).Distinct(), cancellationToken);

        return page with
        {
            Items = [.. page.Items.Select(product =>
                product with { ManufacturerName = names.GetValueOrDefault(product.ManufacturerId) })],
        };
    }

    public async Task<CatalogResult<ProductDto>> GetProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await store.FindProductAsync(productId, cancellationToken);

        return product is null
            ? new(CatalogStatus.NotFound)
            : new(CatalogStatus.Done, await ToDtoAsync(product, cancellationToken));
    }

    public async Task<CatalogResult<ProductDto>> CreateProductAsync(
        SaveProductRequest request, CancellationToken cancellationToken)
    {
        var factoryId = currentUser.CompanyId
            ?? throw new InvalidOperationException("Only a user of a factory can add a product.");
        var product = new Product(Guid.CreateVersion7(), factoryId, request.Gtin, request.Name, request.BoxesPerCarton);
        store.Add(product);

        return await SaveProductAsync("ProductCreated", product, cancellationToken);
    }

    public async Task<CatalogResult<ProductDto>> ChangeProductAsync(
        Guid productId, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await store.FindProductAsync(productId, cancellationToken);
        if (product is null)
        {
            return new(CatalogStatus.NotFound);
        }

        if (!product.CanChangeGtinTo(request.Gtin))
        {
            return new(CatalogStatus.GtinIsFixed);
        }

        product.Change(request.Gtin, request.Name, request.BoxesPerCarton);
        return await SaveProductAsync("ProductChanged", product, cancellationToken);
    }

    public async Task<CatalogResult<BatchDto>> CreateBatchAsync(
        CreateBatchRequest request, CancellationToken cancellationToken)
    {
        var product = await store.FindProductAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return new(CatalogStatus.NotFound);
        }

        var batch = product.AddBatch(Guid.CreateVersion7(), DetailsOf(request), time.Today());
        store.Add(batch);

        return await SaveBatchAsync("BatchCreated", batch, cancellationToken);
    }

    public Task<CatalogResult<BatchDto>> ChangeBatchAsync(
        Guid batchId, ChangeBatchRequest request, CancellationToken cancellationToken) =>
        ChangeBatchAsync(
            batchId, "BatchChanged", batch => batch.Change(DetailsOf(request), time.Today()), cancellationToken);

    public Task<CatalogResult<BatchDto>> CancelBatchAsync(Guid batchId, CancellationToken cancellationToken) =>
        ChangeBatchAsync(batchId, "BatchCancelled", batch => batch.Cancel(), cancellationToken);

    public Task<BatchDetailsDto?> FindAsync(Guid batchId, CancellationToken cancellationToken) =>
        store.FindBatchDetailsAsync(batchId, cancellationToken);

    public Task<Guid?> FindFactoryAsync(Guid productId, CancellationToken cancellationToken) =>
        store.FindFactoryAsync(productId, cancellationToken);

    public Task<Guid?> FindProductIdAsync(string gtin, CancellationToken cancellationToken) =>
        Gtin.Normalize(gtin) is { } normalized
            ? store.FindProductIdAsync(normalized, cancellationToken)
            : Task.FromResult<Guid?>(null);

    public async Task<CatalogResult<BatchDto>> StartAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await store.FindBatchAsync(batchId, cancellationToken);
        if (batch is not { CanChange: true })
        {
            return new(batch is null ? CatalogStatus.NotFound : CatalogStatus.BatchIsFixed);
        }

        if (batch.IsExpired(time.Today()))
        {
            return new(CatalogStatus.BatchIsExpired);
        }

        batch.StartProduction(time.Today());
        audit.Record("ProductionStarted", batch.Id);
        return new(CatalogStatus.Done, ToDto(batch));
    }

    private async Task<CatalogResult<BatchDto>> ChangeBatchAsync(
        Guid batchId, string action, Action<Batch> change, CancellationToken cancellationToken)
    {
        var batch = await store.FindBatchAsync(batchId, cancellationToken);
        if (batch is not { CanChange: true })
        {
            return new(batch is null ? CatalogStatus.NotFound : CatalogStatus.BatchIsFixed);
        }

        change(batch);
        return await SaveBatchAsync(action, batch, cancellationToken);
    }

    private async Task<CatalogResult<ProductDto>> SaveProductAsync(
        string action, Product product, CancellationToken cancellationToken)
    {
        var status = await SaveAsync(action, product.Id, cancellationToken);
        return status is CatalogStatus.Done ? new(status, await ToDtoAsync(product, cancellationToken)) : new(status);
    }

    private async Task<CatalogResult<BatchDto>> SaveBatchAsync(
        string action, Batch batch, CancellationToken cancellationToken)
    {
        var status = await SaveAsync(action, batch.Id, cancellationToken);
        return status is CatalogStatus.Done ? new(status, ToDto(batch)) : new(status);
    }

    private static BatchDto ToDto(Batch batch) =>
        new(batch.Id, batch.ProductId, batch.BatchNumber, batch.ExpiryDate, batch.PlannedQuantity, batch.Status);

    private async Task<CatalogStatus> SaveAsync(string action, Guid targetId, CancellationToken cancellationToken)
    {
        audit.Record(action, targetId);

        return await store.SaveAsync(cancellationToken) switch
        {
            SaveStatus.Saved => CatalogStatus.Done,
            SaveStatus.AlreadyExists => CatalogStatus.AlreadyExists,
            _ => CatalogStatus.ChangedByAnother,
        };
    }

    private async Task<ProductDto> ToDtoAsync(Product product, CancellationToken cancellationToken)
    {
        var names = await companies.GetAsync([product.ManufacturerId], cancellationToken);
        return new ProductDto(product.Id, product.Gtin, product.Name, product.BoxesPerCarton, product.ManufacturerId,
            names.GetValueOrDefault(product.ManufacturerId), product.HasBatches);
    }

    private static BatchDetails DetailsOf(IBatchDetailsRequest request) =>
        new(request.BatchNumber, request.ExpiryDate, request.PlannedQuantity);
}
