using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Infrastructure.Messaging;

namespace PharmaTrace.Infrastructure.Serialization;

/// <summary>Saves the box results of the production line.</summary>
internal sealed class BoxResultConsumer(
    string connectionString, IServiceScopeFactory scopes, ILogger<BoxResultConsumer> logger)
    : QueueConsumer<BoxCheck>("line.box-results", connectionString, scopes, logger)
{
    protected override async Task<string?> HandleAsync(
        IServiceProvider services, BoxCheck message, CancellationToken cancellationToken) =>
        await services.GetRequiredService<ProductionLineService>().RecordCheckAsync(message, cancellationToken) switch
        {
            null => "No box has this serial.",
            CheckOutcome.DifferentResult => "The box already has the other result.",
            _ => null,
        };
}
