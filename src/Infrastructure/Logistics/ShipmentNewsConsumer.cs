using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PharmaTrace.Application.Logistics;
using PharmaTrace.Infrastructure.Messaging;

namespace PharmaTrace.Infrastructure.Logistics;

/// <summary>Writes the news about a shipment for the company that must know it.</summary>
internal sealed class ShipmentNewsConsumer(
    string connectionString, IServiceScopeFactory scopes, ILogger<ShipmentNewsConsumer> logger)
    : QueueConsumer<ShipmentNews>(ShipmentNews.Queue, connectionString, scopes, logger)
{
    protected override async Task<string?> HandleAsync(
        IServiceProvider services, ShipmentNews message, CancellationToken cancellationToken)
    {
        await services.GetRequiredService<INoticeStore>().SaveAsync(message, cancellationToken);
        return null;
    }
}
