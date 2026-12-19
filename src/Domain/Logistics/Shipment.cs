namespace PharmaTrace.Domain.Logistics;

public enum ShipmentStatus
{
    /// <summary>Pallets and cartons can go on and come off. Nothing has left yet.</summary>
    Draft = 1,

    /// <summary>The truck has left. It cannot change or be cancelled: the destination must receive it.</summary>
    InTransit = 2,

    /// <summary>Cancelled before it left.</summary>
    Cancelled = 3,

    /// <summary>Everything arrived.</summary>
    Received = 4,

    /// <summary>
    /// The destination finished, but something was missing. It stays like this when a missing unit
    /// comes later, so the history stays true.
    /// </summary>
    ReceivedWithDifferences = 5,
}

/// <summary>Pallets and loose cartons that travel together from one location to another.</summary>
public sealed class Shipment
{
    public Shipment(
        Guid id, long number, Guid fromCompanyId, Guid fromLocationId, Guid toCompanyId, Guid toLocationId,
        DateTimeOffset createdAt)
    {
        if (fromLocationId == toLocationId)
        {
            throw new ArgumentException("A shipment goes to another location.", nameof(toLocationId));
        }

        Id = id;
        Number = number;
        FromCompanyId = fromCompanyId;
        FromLocationId = fromLocationId;
        ToCompanyId = toCompanyId;
        ToLocationId = toLocationId;
        Status = ShipmentStatus.Draft;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    /// <summary>A short number that people can read and say. The screens show it as SH-1042.</summary>
    public long Number { get; private set; }

    public Guid FromCompanyId { get; private set; }

    public Guid FromLocationId { get; private set; }

    /// <summary>The same as FromCompanyId when a company moves goods between its own locations.</summary>
    public Guid ToCompanyId { get; private set; }

    public Guid ToLocationId { get; private set; }

    public ShipmentStatus Status { get; private set; }

    public int PalletCount { get; private set; }

    /// <summary>Only loose cartons. The cartons on a pallet travel with the pallet.</summary>
    public int CartonCount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ShippedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public int ArrivedPalletCount { get; private set; }

    public int ArrivedCartonCount { get; private set; }

    /// <summary>When the destination finished. A unit that comes after this is late.</summary>
    public DateTimeOffset? ReceivedAt { get; private set; }

    public bool IsComplete => ArrivedPalletCount == PalletCount && ArrivedCartonCount == CartonCount;

    /// <summary>The truck has left, and at least one unit is still missing or not scanned.</summary>
    public bool CanArrive =>
        Status is ShipmentStatus.InTransit or ShipmentStatus.ReceivedWithDifferences && !IsComplete;

    /// <summary>At least one unit must arrive. A truck that never came stays "in transit".</summary>
    public bool CanReceive => Status is ShipmentStatus.InTransit && ArrivedPalletCount + ArrivedCartonCount > 0;

    public bool CanShip => Status is ShipmentStatus.Draft && PalletCount + CartonCount > 0;

    /// <summary>The counts change with every unit, so two requests at once cannot both change the shipment.</summary>
    public ShipmentUnit Add(Guid unitId, bool isPallet, DateTimeOffset now)
    {
        ThrowIfNotDraft();
        PalletCount += isPallet ? 1 : 0;
        CartonCount += isPallet ? 0 : 1;
        return new ShipmentUnit(Id, unitId, now);
    }

    public void Remove(bool isPallet)
    {
        ThrowIfNotDraft();
        if ((isPallet ? PalletCount : CartonCount) == 0)
        {
            throw new InvalidOperationException("The shipment has no such unit.");
        }

        PalletCount -= isPallet ? 1 : 0;
        CartonCount -= isPallet ? 0 : 1;
    }

    public void Ship(DateTimeOffset now)
    {
        if (!CanShip)
        {
            throw new InvalidOperationException("Only a draft with a pallet or a carton can be sent.");
        }

        Status = ShipmentStatus.InTransit;
        ShippedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        ThrowIfNotDraft();
        Status = ShipmentStatus.Cancelled;
        CancelledAt = now;
    }

    /// <summary>
    /// Counts a unit that the destination scanned. The counts change the row, so a scan and "Finish"
    /// at the same moment cannot both win.
    /// </summary>
    public void Arrive(ShipmentUnit unit, bool isPallet, DateTimeOffset now)
    {
        if (!CanArrive || unit.ShipmentId != Id || unit.ArrivedAt is not null)
        {
            throw new InvalidOperationException("This unit cannot arrive with this shipment.");
        }

        unit.Arrive(now);
        ArrivedPalletCount += isPallet ? 1 : 0;
        ArrivedCartonCount += isPallet ? 0 : 1;
    }

    /// <summary>The destination finishes. Units that did not arrive stay in transit.</summary>
    public void Receive(DateTimeOffset now)
    {
        if (!CanReceive)
        {
            throw new InvalidOperationException("Only a shipment on the way with an arrived unit can be received.");
        }

        Status = IsComplete ? ShipmentStatus.Received : ShipmentStatus.ReceivedWithDifferences;
        ReceivedAt = now;
    }

    private void ThrowIfNotDraft()
    {
        if (Status is not ShipmentStatus.Draft)
        {
            throw new InvalidOperationException("Only a draft can change.");
        }
    }
}

/// <summary>One pallet or loose carton of a shipment.</summary>
public sealed class ShipmentUnit
{
    internal ShipmentUnit(Guid shipmentId, Guid unitId, DateTimeOffset addedAt)
    {
        ShipmentId = shipmentId;
        UnitId = unitId;
        AddedAt = addedAt;
        IsActive = true;
    }

    public Guid ShipmentId { get; private set; }

    public Guid UnitId { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    /// <summary>The shipment holds the unit now. A unit is active in only one shipment; the database checks it.</summary>
    public bool IsActive { get; private set; }

    /// <summary>When the destination scanned it. Null: not scanned yet, or missing.</summary>
    public DateTimeOffset? ArrivedAt { get; private set; }

    public void Release() => IsActive = false;

    internal void Arrive(DateTimeOffset now) => ArrivedAt = now;
}
