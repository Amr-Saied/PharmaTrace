using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace PharmaTrace.Infrastructure.Health;

internal sealed class SqlServerHealthCheck(string connectionString) : IHealthCheck
{
    // The driver can retry for longer than the health check time limit.
    // A health check must answer fast, so it tries once with short limits.
    private readonly string _connectionString = new SqlConnectionStringBuilder(connectionString)
    {
        ConnectTimeout = 3,
        ConnectRetryCount = 0,
        CommandTimeout = 3,
    }.ConnectionString;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
