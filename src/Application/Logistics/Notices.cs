using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Logistics;

namespace PharmaTrace.Application.Logistics;

/// <summary>The message that tells a company about a shipment. Id makes a second delivery harmless.</summary>
public sealed record ShipmentNews(
    Guid Id, Guid CompanyId, Guid ShipmentId, NoticeType Type, DateTimeOffset HappenedAt)
{
    public const string Queue = "logistics.shipment-news";

    public static ShipmentNews For(Shipment shipment, NoticeType type, DateTimeOffset now) => new(
        Guid.CreateVersion7(),
        type is NoticeType.OnTheWay ? shipment.ToCompanyId : shipment.FromCompanyId,
        shipment.Id, type, now);
}

public interface INoticeStore
{
    /// <summary>The newest comes first. Only the notices of the current user's company.</summary>
    Task<Page<NoticeDto>> ListAsync(NoticeListRequest request, CancellationToken cancellationToken);

    /// <summary>Saves the notice of a message. The same message a second time changes nothing.</summary>
    Task SaveAsync(ShipmentNews news, CancellationToken cancellationToken);
}
