namespace PharmaTrace.Domain.Logistics;

/// <summary>
/// A pallet or carton that the destination scanned, but that is not in the shipment. It is refused
/// and written down for the report of differences.
/// </summary>
public sealed class ShipmentExtra(Guid shipmentId, string sscc, DateTimeOffset scannedAt, Guid userId)
{
    public Guid ShipmentId { get; private set; } = shipmentId;

    /// <summary>Only the code. The unit can belong to any company, or to nobody we know.</summary>
    public string Sscc { get; private set; } = sscc;

    public DateTimeOffset ScannedAt { get; private set; } = scannedAt;

    public Guid UserId { get; private set; } = userId;
}
