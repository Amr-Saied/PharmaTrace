using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Serialization;

namespace PharmaTrace.Api.Serialization;

/// <summary>A fast line changes a batch many times in a second. This sends at most one signal per second.</summary>
internal sealed partial class ProductionNotifier(
    IHubContext<ProductionHub> hub, IServiceScopeFactory scopes, TimeProvider time, ILogger<ProductionNotifier> logger)
    : BackgroundService, IProductionNotifier
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    // The batch and its product.
    private readonly ConcurrentDictionary<Guid, Guid> _changed = new();

    public void BatchChanged(Guid batchId, Guid productId) => _changed[batchId] = productId;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var batchId in _changed.Keys)
            {
                if (_changed.TryRemove(batchId, out var productId))
                {
                    await SendAsync(batchId, productId, stoppingToken);
                }
            }
        }
    }

    private async Task SendAsync(Guid batchId, Guid productId, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var factoryId = await scope.ServiceProvider.GetRequiredService<IBatchProduction>()
                .FindFactoryAsync(productId, stoppingToken);
            await hub.Clients.Groups(ProductionHub.AdminGroup, ProductionHub.CompanyGroup($"{factoryId}"))
                .SendAsync(ProductionHub.BatchChanged, batchId, stoppingToken);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // A lost signal is not important. The next one, or a reload, shows the right numbers.
            LogNotSent(exception);
        }
    }

    [LoggerMessage(LogLevel.Warning, "The live progress was not sent.")]
    private partial void LogNotSent(Exception exception);
}
