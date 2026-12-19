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

    /// <summary>On the way to another location. The cartons on a pallet stay Closed and follow the pallet.</summary>
    InTransit = 3,

    /// <summary>Closed, and arrived at its new location. It can travel again.</summary>
    Received = 4,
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

    /// <summary>The pallet that has this carton. A pallet is never inside another unit.</summary>
    public Guid? ParentId { get; private set; }

    /// <summary>How many cartons are on this pallet. There is no maximum.</summary>
    public int CartonCount { get; private set; }

    /// <summary>The shipment that holds this unit now, from the first scan until it arrives.</summary>
    public Guid? ShipmentId { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Closed, and at its location: packed there, or received there.</summary>
    public bool IsReady => Status is UnitStatus.Closed or UnitStatus.Received;

    public bool IsFull => BoxCount >= Capacity;

    public static LogisticUnit OpenCarton(
        Guid id, string sscc, Guid companyId, Guid locationId, DateTimeOffset now) =>
        new(id, sscc, UnitType.Carton, companyId, locationId, now);

    public static LogisticUnit OpenPallet(
        Guid id, string sscc, Guid companyId, Guid locationId, DateTimeOffset now) =>
        new(id, sscc, UnitType.Pallet, companyId, locationId, now);

    /// <summary>Only a closed carton that is on no pallet and in no shipment, from the same place. Batches may be mixed.</summary>
    public void AddCarton(LogisticUnit carton)
    {
        if (Type is not UnitType.Pallet || Status is not UnitStatus.Open
            || carton is not { Type: UnitType.Carton, IsReady: true, ParentId: null, ShipmentId: null }
            || carton.LocationId != LocationId)
        {
            throw new InvalidOperationException("This carton cannot go on this pallet.");
        }

        carton.ParentId = Id;
        CartonCount++;
    }

    public void RemoveCarton(LogisticUnit carton)
    {
        if (Status is not UnitStatus.Open || carton.ParentId != Id)
        {
            throw new InvalidOperationException("The carton is not on this open pallet.");
        }

        carton.ParentId = null;
        CartonCount--;
    }

    /// <summary>Null means the box can go in.</summary>
    public PackRefusal? CheckBox(Guid batchId) =>
        Status is not UnitStatus.Open ? PackRefusal.CartonNotOpen
        : BatchId is { } own && own != batchId ? PackRefusal.OtherBatch
        : IsFull ? PackRefusal.CartonFull
        : null;

    public void AddBox(Guid productId, Guid batchId, int boxesPerCarton)
    {
        if (Type is not UnitType.Carton)
        {
            throw new InvalidOperationException("Boxes go into cartons, not onto pallets.");
        }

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

    public bool CanClose => Status is UnitStatus.Open && (BoxCount > 0 || CartonCount > 0);

    public void Close(DateTimeOffset now)
    {
        if (!CanClose)
        {
            throw new InvalidOperationException("Only an open carton or pallet with something in it can close.");
        }

        Status = UnitStatus.Closed;
        ClosedAt = now;
    }

    /// <summary>A closed pallet or a closed loose carton that no other shipment holds.</summary>
    public bool CanGoOnShipment => IsReady && ParentId is null && ShipmentId is null;

    public void Reserve(Guid shipmentId)
    {
        if (!CanGoOnShipment)
        {
            throw new InvalidOperationException("Only a closed, free pallet or carton can go on a shipment.");
        }

        ShipmentId = shipmentId;
    }

    public void Release(Guid shipmentId)
    {
        ThrowIfNotReservedFor(shipmentId);
        ShipmentId = null;
    }

    public void Ship(Guid shipmentId)
    {
        ThrowIfNotReservedFor(shipmentId);
        Status = UnitStatus.InTransit;
    }

    /// <summary>
    /// The unit now belongs to the company at its new location. The cartons on a pallet do not
    /// change: they take the company and the location from their pallet.
    /// </summary>
    public void Receive(Guid shipmentId, Guid companyId, Guid locationId)
    {
        if (ShipmentId != shipmentId || Status is not UnitStatus.InTransit)
        {
            throw new InvalidOperationException("This unit is not on the way with this shipment.");
        }

        Status = UnitStatus.Received;
        ShipmentId = null;
        CompanyId = companyId;
        LocationId = locationId;
    }

    private void ThrowIfNotReservedFor(Guid shipmentId)
    {
        if (ShipmentId != shipmentId || !IsReady)
        {
            throw new InvalidOperationException("This shipment does not hold the unit, or it has left already.");
        }
    }
}
