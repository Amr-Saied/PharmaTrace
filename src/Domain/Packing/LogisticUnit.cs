namespace PharmaTrace.Domain.Packing;

public enum UnitType
{
    Carton = 1,
    Pallet = 2,
}

public enum UnitStatus
{
    /// <summary>Boxes can go in and come out.</summary>
    Open = 1,

    /// <summary>Nothing changes until the carton is opened again (milestone 7).</summary>
    Closed = 2,
}

public enum PackRefusal
{
    CartonNotOpen,
    CartonFull,
    OtherBatch,
}

/// <summary>A carton or a pallet with its own SSCC code. The plan calls both "logistic units".</summary>
public sealed class LogisticUnit
{
    private LogisticUnit(Guid id, string sscc, UnitType type, Guid companyId, Guid locationId, DateTimeOffset openedAt)
    {
        Id = id;
        Sscc = sscc;
        Type = type;
        CompanyId = companyId;
        LocationId = locationId;
        Status = UnitStatus.Open;
        OpenedAt = openedAt;
    }

    public Guid Id { get; private set; }

    public string Sscc { get; private set; }

    public UnitType Type { get; private set; }

    public UnitStatus Status { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid LocationId { get; private set; }

    /// <summary>The first box decides the batch of a carton. All other boxes must have the same one.</summary>
    public Guid? BatchId { get; private set; }

    public Guid? ProductId { get; private set; }

    /// <summary>The boxes per carton of the product when the first box went in.</summary>
    public int? Capacity { get; private set; }

    public int BoxCount { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public bool IsFull => BoxCount >= Capacity;

    public static LogisticUnit OpenCarton(
        Guid id, string sscc, Guid companyId, Guid locationId, DateTimeOffset now) =>
        new(id, sscc, UnitType.Carton, companyId, locationId, now);

    /// <summary>Null means the box can go in.</summary>
    public PackRefusal? CheckBox(Guid batchId) =>
        Status is not UnitStatus.Open ? PackRefusal.CartonNotOpen
        : BatchId is { } own && own != batchId ? PackRefusal.OtherBatch
        : IsFull ? PackRefusal.CartonFull
        : null;

    public void AddBox(Guid productId, Guid batchId, int boxesPerCarton)
    {
        if (CheckBox(batchId) is { } refusal)
        {
            throw new InvalidOperationException($"The box cannot go in: {refusal}.");
        }

        if (BoxCount == 0)
        {
            ProductId = productId;
            BatchId = batchId;
            Capacity = boxesPerCarton;
        }

        BoxCount++;
    }

    /// <summary>An empty carton can take a box of any batch again.</summary>
    public void RemoveBox()
    {
        if (Status is not UnitStatus.Open || BoxCount == 0)
        {
            throw new InvalidOperationException("Only an open carton with boxes can give one back.");
        }

        if (--BoxCount == 0)
        {
            ProductId = null;
            BatchId = null;
            Capacity = null;
        }
    }

    public bool CanClose => Status is UnitStatus.Open && BoxCount > 0;

    public void Close(DateTimeOffset now)
    {
        if (!CanClose)
        {
            throw new InvalidOperationException("Only an open carton with boxes can close.");
        }

        Status = UnitStatus.Closed;
        ClosedAt = now;
    }
}
