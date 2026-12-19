namespace PharmaTrace.Domain.Logistics;

public enum NoticeType
{
    /// <summary>For the destination: a shipment has left and comes to you.</summary>
    OnTheWay = 1,

    /// <summary>For the sender: everything arrived.</summary>
    Received = 2,

    /// <summary>For the sender: something was missing.</summary>
    ReceivedWithDifferences = 3,

    /// <summary>For the sender: a missing unit came later.</summary>
    LateArrival = 4,
}

/// <summary>Short news for one company about a shipment.</summary>
public sealed class Notice(Guid id, Guid companyId, Guid shipmentId, NoticeType type, DateTimeOffset happenedAt)
{
    /// <summary>
    /// The id of the message that brought it. If the same message comes twice, the second notice
    /// has the same id, so the database refuses it.
    /// </summary>
    public Guid Id { get; private set; } = id;

    public Guid CompanyId { get; private set; } = companyId;

    public Guid ShipmentId { get; private set; } = shipmentId;

    public NoticeType Type { get; private set; } = type;

    public DateTimeOffset HappenedAt { get; private set; } = happenedAt;
}
