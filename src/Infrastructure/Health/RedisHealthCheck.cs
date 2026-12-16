using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace PharmaTrace.Infrastructure.Health;

internal sealed class RedisHealthCheck(string connectionString) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // ConnectAsync has no CancellationToken, so WaitAsync applies the time limit.
        await using var connection = await ConnectionMultiplexer.ConnectAsync(connectionString)
            .WaitAsync(cancellationToken);
        await connection.GetDatabase().PingAsync().WaitAsync(cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
