namespace PharmaTrace.Domain.Catalog;

public enum BatchStatus
{
    /// <summary>Production has not started. The batch can still change.</summary>
    Planned = 1,

    Cancelled = 2,

    /// <summary>Production started, and every box has its serial.</summary>
    Active = 3,
}

public sealed record BatchDetails(string BatchNumber, DateOnly ExpiryDate, int PlannedQuantity);

/// <summary>Boxes of one product that are made together. They share the expiry date.</summary>
public sealed class Batch
{
    public const int MaximumQuantity = 100_000;

    /// <summary>GS1 allows at most 20 characters for a batch number in a DataMatrix.</summary>
    public const int MaximumNumberLength = 20;

    internal Batch(Guid id, Guid productId, BatchDetails details, DateOnly today)
    {
        Id = id;
        ProductId = productId;
        Status = BatchStatus.Planned;
        BatchNumber = "";
        SetDetails(details, today);
    }

    // For EF Core, which reads saved rows.
    private Batch() => BatchNumber = "";

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public Product? Product { get; private set; }

    public string BatchNumber { get; private set; }

    public DateOnly ExpiryDate { get; private set; }

    public int PlannedQuantity { get; private set; }

    public BatchStatus Status { get; private set; }

    public bool CanChange => Status is BatchStatus.Planned;

    public static bool IsValidNumber(string? number) =>
        number is { Length: > 0 and <= MaximumNumberLength }
        && number.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '/' or '.');

    public void Change(BatchDetails details, DateOnly today)
    {
        ThrowIfFixed();
        SetDetails(details, today);
    }

    /// <summary>A cancelled batch stays in the list, and its number is never used again.</summary>
    public void Cancel()
    {
        ThrowIfFixed();
        Status = BatchStatus.Cancelled;
    }

    /// <summary>Boxes that are already expired are never made.</summary>
    public bool IsExpired(DateOnly today) => ExpiryDate <= today;

    public void StartProduction(DateOnly today)
    {
        ThrowIfFixed();
        if (IsExpired(today))
        {
            throw new InvalidOperationException("An expired batch cannot start.");
        }

        Status = BatchStatus.Active;
    }

    private void SetDetails(BatchDetails details, DateOnly today)
    {
        if (!IsValidNumber(details.BatchNumber))
        {
            throw new ArgumentException("The batch number is not valid.", nameof(details));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(details.ExpiryDate, today);
        ArgumentOutOfRangeException.ThrowIfLessThan(details.PlannedQuantity, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(details.PlannedQuantity, MaximumQuantity);

        BatchNumber = details.BatchNumber;
        ExpiryDate = details.ExpiryDate;
        PlannedQuantity = details.PlannedQuantity;
    }

    private void ThrowIfFixed()
    {
        if (!CanChange)
        {
            throw new InvalidOperationException($"A batch with status {Status} cannot change.");
        }
    }
}
