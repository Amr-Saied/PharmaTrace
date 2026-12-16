using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace PharmaTrace.Infrastructure.Health;

internal sealed class RabbitMqHealthCheck(string connectionString) : IHealthCheck
{
    private readonly ConnectionFactory _factory = new()
    {
        Uri = new Uri(connectionString),
        AutomaticRecoveryEnabled = false,
    };

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var connection = await _factory.CreateConnectionAsync("health-check", cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
