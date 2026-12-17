using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Application.Serialization;

/// <summary>Gives every box of a batch its serial.</summary>
public sealed class SerializationService(IBatchProduction batches, IBoxStore boxes)
{
    /// <summary>The batch becomes Active and gets all its boxes in one transaction.</summary>
    public async Task<CatalogResult<BatchDto>> StartProductionAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var started = await batches.StartAsync(batchId, cancellationToken);
        if (started is not { Status: CatalogStatus.Done, Value: { } batch })
        {
            return started;
        }

        var serials = SerialNumber.CreateMany(batch.PlannedQuantity);

        return await boxes.SaveWithBoxesAsync(batch.ProductId, batch.Id, serials, cancellationToken) switch
        {
            SaveStatus.Saved => started,
            SaveStatus.ChangedByAnother => new(CatalogStatus.ChangedByAnother),
            // A new random serial was already used for this product. Nothing is saved, and the next try gets new ones.
            _ => new(CatalogStatus.SerialExists),
        };
    }

    /// <summary>Returns null if the user cannot see this batch.</summary>
    public async Task<Page<BoxDto>?> ListBoxesAsync(
        Guid batchId, BoxListRequest request, CancellationToken cancellationToken)
    {
        var batch = await batches.FindAsync(batchId, cancellationToken);
        if (batch is null)
        {
            return null;
        }

        var page = await boxes.ListAsync(batchId, request, cancellationToken);
        return new Page<BoxDto>(
            [.. page.Items.Select(box => new BoxDto(box.Id, box.Serial, box.Status,
                BoxCode.Create(batch.Gtin, batch.ExpiryDate, batch.BatchNumber, box.Serial)))],
            page.PageNumber, page.PageSize, page.Total);
    }
}
