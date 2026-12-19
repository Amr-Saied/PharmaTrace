using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Logistics;
using PharmaTrace.Domain.Logistics;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Logistics;

internal sealed class NoticeStore(PharmaTraceDbContext db) : INoticeStore
{
    public async Task<Page<NoticeDto>> ListAsync(NoticeListRequest request, CancellationToken cancellationToken)
    {
        var query =
            from notice in db.Notices.AsNoTracking()
            join shipment in db.Shipments on notice.ShipmentId equals shipment.Id
            orderby notice.HappenedAt descending, notice.Id
            select new { notice.Id, notice.Type, notice.ShipmentId, shipment.Number, notice.HappenedAt };
        var page = await query.ToPageAsync(request, cancellationToken);
        return new(
            [.. page.Items.Select(notice => new NoticeDto(
                notice.Id, notice.Type, notice.ShipmentId, ShipmentViews.NumberText(notice.Number), notice.HappenedAt))],
            page.PageNumber, page.PageSize, page.Total);
    }

    public async Task SaveAsync(ShipmentNews news, CancellationToken cancellationToken)
    {
        db.Notices.Add(new Notice(news.Id, news.CompanyId, news.ShipmentId, news.Type, news.HappenedAt));

        // "Already exists" means: this message came before. Then the work is done.
        await db.TrySaveAsync(cancellationToken);
    }
}
