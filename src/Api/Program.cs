using System.Text.Json.Serialization;
using FluentValidation;
using PharmaTrace.Api;
using PharmaTrace.Api.Catalog;
using PharmaTrace.Api.Identity;
using PharmaTrace.Api.Serialization;
using PharmaTrace.Application.Identity;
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

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();
builder.Services.AddApiAuthentication();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (DemoDataCommand.IsRequested(args))
{
    return await DemoDataCommand.RunAsync(app);
}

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

app.Run();
return 0;
