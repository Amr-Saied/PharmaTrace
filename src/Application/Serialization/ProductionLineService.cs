using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Application.Serialization;

/// <summary>What the machines of the factory need: boxes to print, and a place for the results.</summary>
public sealed class ProductionLineService(IBatchProduction batches, IBoxStore boxes, IProductionNotifier notifier)
{
    /// <summary>The started batches of the user's factory that still have boxes to print, oldest first.</summary>
    public async Task<IReadOnlyList<WaitingBatchDto>> ListWaitingBatchesAsync(CancellationToken cancellationToken)
    {
        var result = new List<WaitingBatchDto>();
        foreach (var (batchId, waiting) in await boxes.CountWaitingAsync(cancellationToken))
        {
            if (await batches.FindAsync(batchId, cancellationToken) is { } batch)
            {
                result.Add(new WaitingBatchDto(
                    batch.Id, batch.ProductId, batch.ProductName, batch.BatchNumber, waiting));
            }
        }

        return result;
    }

    public Task<IReadOnlyList<BoxRow>> ListWaitingBoxesAsync(
        Guid batchId, long afterId, int count, CancellationToken cancellationToken) =>
        boxes.ListWaitingAsync(batchId, afterId, count, cancellationToken);

    /// <summary>Returns null if the box does not exist. The sender is a machine, so there is no current user.</summary>
    public async Task<CheckOutcome?> RecordCheckAsync(BoxCheck check, CancellationToken cancellationToken)
    {
        var box = await boxes.FindForLineAsync(check.ProductId, check.Serial, cancellationToken);
        if (box is null)
        {
            return null;
        }

        var outcome = box.RecordCheck(check.IsGood, check.CheckedAt);
        if (outcome is CheckOutcome.Recorded)
        {
            if (await boxes.SaveAsync(cancellationToken) is not SaveStatus.Saved)
            {
                throw new InvalidOperationException("Another message changed this box at the same moment.");
            }

            notifier.BatchChanged(box.BatchId, box.ProductId);
        }

        return outcome;
    }

    /// <summary>Returns null if the user cannot see this batch.</summary>
    public async Task<ProgressDto?> GetProgressAsync(Guid batchId, CancellationToken cancellationToken)
    {
        if (await batches.FindAsync(batchId, cancellationToken) is null)
        {
            return null;
        }

        var counts = await boxes.CountByStatusAsync(batchId, cancellationToken);
        var waiting = counts.GetValueOrDefault(BoxStatus.SerialReserved);
        var bad = counts.GetValueOrDefault(BoxStatus.Rejected);
        return new ProgressDto(counts.Values.Sum() - waiting - bad, bad, waiting);
    }
}
