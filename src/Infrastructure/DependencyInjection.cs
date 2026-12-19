using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Logistics;
using PharmaTrace.Application.Packing;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Application.Tracing;
using PharmaTrace.Infrastructure.Catalog;
using PharmaTrace.Infrastructure.Health;
using PharmaTrace.Infrastructure.Identity;
using PharmaTrace.Infrastructure.Logistics;
using PharmaTrace.Infrastructure.Messaging;
using PharmaTrace.Infrastructure.Packing;
using PharmaTrace.Infrastructure.Persistence;
using PharmaTrace.Infrastructure.Serialization;
using PharmaTrace.Infrastructure.Tracing;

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

        services.AddDbContext<PharmaTraceDbContext>(options => options
            .UseSqlServer(sqlServer)
            .UseSeeding((db, _) => FirstAdmin.Create(db, configuration)));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<JwtSettings>();
        services.AddSingleton<IPasswords, Passwords>();
        services.AddSingleton<IAccessTokenIssuer, AccessTokenIssuer>();
        services.AddScoped<IIdentityStore, IdentityStore>();
        services.AddScoped<IAdministrationStore, AdministrationStore>();
        services.AddScoped<ICompanyNames, CompanyNames>();
        services.AddScoped<IAuditTrail, AuditTrail>();
        services.AddScoped<ICompanyDirectory, CompanyDirectory>();
        services.AddScoped<IShippingPlaces, ShippingPlaces>();
        services.AddScoped<AuthService>();
        services.AddScoped<AdministrationService>();
        services.AddScoped<ICatalogStore, CatalogStore>();
        services.AddScoped<CatalogService>();
        services.AddScoped<IBatchProduction>(provider => provider.GetRequiredService<CatalogService>());
        services.AddScoped<IBatchExpiry, BatchExpiry>();
        services.AddScoped<IBoxStore, BoxStore>();
        services.AddScoped<SerializationService>();
        services.AddScoped<ProductionLineService>();
        services.AddScoped<IBoxPacking, BoxPacking>();
        services.AddScoped<ITraceLog, TraceLog>();
        services.AddScoped<IPackingStore, PackingStore>();
        services.AddScoped<UnitOpening>();
        services.AddScoped<PackingService>();
        services.AddScoped<PalletService>();
        services.AddScoped<IUnitShipping, UnitShipping>();
        services.AddScoped<IShipmentStore, ShipmentStore>();
        services.AddScoped<ShipmentViews>();
        services.AddScoped<ShipmentService>();
        services.AddScoped<ReceivingService>();
        services.AddScoped<INoticeStore, NoticeStore>();
        services.AddScoped<IOutbox, Outbox>();
        services.AddScoped<IDoneRequests, DoneRequests>();
        services.AddHostedService(provider =>
            ActivatorUtilities.CreateInstance<BoxResultConsumer>(provider, rabbitMq));
        services.AddHostedService(provider =>
            ActivatorUtilities.CreateInstance<ShipmentNewsConsumer>(provider, rabbitMq));
        services.AddHostedService(provider =>
            ActivatorUtilities.CreateInstance<OutboxSender>(provider, rabbitMq));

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
