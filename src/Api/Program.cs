using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.HttpLogging;
using PharmaTrace.Api;
using PharmaTrace.Api.Catalog;
using PharmaTrace.Api.Identity;
using PharmaTrace.Api.Logistics;
using PharmaTrace.Api.Packing;
using PharmaTrace.Api.Serialization;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Local: text that is easy to read. Everywhere else: JSON that log tools can search.
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(options =>
    {
        options.IncludeScopes = true;
        options.UseUtcTimestamp = true;
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    });
}

// One line for each request. It has no query string, because that can contain an access token (SignalR).
builder.Services.AddHttpLogging(options =>
{
    options.CombineLogs = true;
    options.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath
        | HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
});

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();
builder.Services.AddApiAuthentication();
builder.Services.AddProblemDetails();
builder.Services.AddGrpc();
builder.Services.AddSignalR();
builder.Services.AddSingleton<ProductionNotifier>();
builder.Services.AddSingleton<IProductionNotifier>(provider => provider.GetRequiredService<ProductionNotifier>());
builder.Services.AddHostedService(provider => provider.GetRequiredService<ProductionNotifier>());
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (DemoDataCommand.IsRequested(args))
{
    return await DemoDataCommand.RunAsync(app);
}

app.UseHttpLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.MapHealthEndpoints();

var api = app.MapGroup("/api/v1");
api.MapAuthEndpoints();
api.MapAdministrationEndpoints();
api.MapCatalogEndpoints();
api.MapSerializationEndpoints();
api.MapPackingEndpoints();
api.MapPalletEndpoints();
api.MapShipmentEndpoints();

app.MapGrpcService<ProductionLineGrpcService>().RequireAuthorization(Policies.FactoryOperator);
app.MapHub<ProductionHub>($"{Authentication.HubsPath}/production", options =>
    options.CloseOnAuthenticationExpiration = true);

app.Run();
return 0;
