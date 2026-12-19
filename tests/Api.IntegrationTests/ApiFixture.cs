using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaTrace.Infrastructure.Persistence;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;

namespace PharmaTrace.Api.IntegrationTests;

/// <summary>Test classes in this collection share one API and run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class SharedApi : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}

/// <summary>Starts the API with real services. Use the same image versions as docker-compose.yml.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@pharmatrace.test";
    public const string AdminPassword = "Test_Only_Password_1";

    private MsSqlContainer _sqlServer = NewSqlServer();

    private readonly RabbitMqContainer _rabbitMq =
        new RabbitMqBuilder("rabbitmq:4.4.2-management-alpine").Build();

    public string RabbitMqUrl => _rabbitMq.GetConnectionString();

    public string SqlServerUrl => _sqlServer.GetConnectionString();

    public RedisContainer Redis { get; } = new RedisBuilder("redis:8.12.2-alpine").Build();

    /// <summary>"stop_app" and "start_app" stop only the broker. The container and its port stay.</summary>
    public async Task RabbitMqCommandAsync(string command)
    {
        var result = await _rabbitMq.ExecAsync(["rabbitmqctl", command]);
        Assert.True(result.ExitCode == 0, result.Stderr);
    }

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(StartSqlServerAsync(), _rabbitMq.StartAsync(), Redis.StartAsync());

        // The same steps as "dotnet ef database update": the migrations, then the first Admin.
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>().Database.Migrate();
    }

    private static MsSqlContainer NewSqlServer() =>
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-CU11-ubuntu-24.04").Build();

    /// <summary>
    /// SQL Server sometimes stops with an internal error while it starts (about 1 start in 20).
    /// Then every test of the collection would fail, so a new container gets two more chances.
    /// </summary>
    private async Task StartSqlServerAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _sqlServer.StartAsync();
                return;
            }
            catch (ContainerNotRunningException problem) when (attempt < 3)
            {
                await Console.Error.WriteLineAsync($"SQL Server stopped while starting. New container, try {attempt + 1}. {problem.Message}");
                await _sqlServer.DisposeAsync();
                _sqlServer = NewSqlServer();
            }
        }
    }

    /// <summary>A browser-like client: it keeps cookies and uses HTTPS.</summary>
    public HttpClient CreateHttpsClient(bool handleCookies = true) => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = handleCookies,
    });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sqlServer = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "PharmaTrace",
        };

        builder.UseSetting("ConnectionStrings:SqlServer", sqlServer.ConnectionString);
        builder.UseSetting("ConnectionStrings:Redis", Redis.GetConnectionString());
        builder.UseSetting("ConnectionStrings:RabbitMq", _rabbitMq.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", "test-only-key-test-only-key-test-only-key");
        builder.UseSetting("FirstAdmin:Email", AdminEmail);
        builder.UseSetting("FirstAdmin:Password", AdminPassword);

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
