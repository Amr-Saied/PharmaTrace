using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PharmaTrace.Infrastructure.Health;

namespace PharmaTrace.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Health checks with this tag decide if the app is ready for requests.</summary>
    public const string ReadyTag = "ready";

    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(5);

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var sqlServer = RequiredConnectionString(configuration, "SqlServer");
        var redis = RequiredConnectionString(configuration, "Redis");
        var rabbitMq = RequiredConnectionString(configuration, "RabbitMq");

        services.AddHealthChecks()
            .AddCheck("sqlserver", new SqlServerHealthCheck(sqlServer), tags: [ReadyTag], timeout: CheckTimeout)
            .AddCheck("redis", new RedisHealthCheck(redis), tags: [ReadyTag], timeout: CheckTimeout)
            .AddCheck("rabbitmq", new RabbitMqHealthCheck(rabbitMq), tags: [ReadyTag], timeout: CheckTimeout);

        return services;
    }

    private static string RequiredConnectionString(IConfiguration configuration, string name)
    {
        var value = configuration.GetConnectionString(name);

        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException(
                $"ConnectionStrings:{name} is missing. Copy src/Api/appsettings.Development.example.json to appsettings.Development.json.")
            : value;
    }
}
