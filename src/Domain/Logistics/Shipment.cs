namespace PharmaTrace.Domain.Logistics;

public enum ShipmentStatus
{
    /// <summary>Pallets and cartons can go on and come off. Nothing has left yet.</summary>
    Draft = 1,

    /// <summary>The truck has left. It cannot change or be cancelled: the destination must receive it.</summary>
    InTransit = 2,

    /// <summary>Cancelled before it left.</summary>
    Cancelled = 3,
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

    public void Release() => IsActive = false;
}
