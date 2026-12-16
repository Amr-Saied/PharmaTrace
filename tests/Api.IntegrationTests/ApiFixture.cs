using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;

namespace PharmaTrace.Api.IntegrationTests;

/// <summary>Starts the API with real services. Use the same image versions as docker-compose.yml.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-CU11-ubuntu-24.04").Build();

    private readonly RabbitMqContainer _rabbitMq =
        new RabbitMqBuilder("rabbitmq:4.4.2-management-alpine").Build();

    public RedisContainer Redis { get; } = new RedisBuilder("redis:8.12.2-alpine").Build();

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_sqlServer.StartAsync(), _rabbitMq.StartAsync(), Redis.StartAsync());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:SqlServer", _sqlServer.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", Redis.GetConnectionString());
        builder.UseSetting("ConnectionStrings:RabbitMq", _rabbitMq.GetConnectionString());

        // Not "Development", so a developer's own settings file cannot change the result.
        builder.UseEnvironment("Testing");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
        await _rabbitMq.DisposeAsync();
        await Redis.DisposeAsync();
    }
}
