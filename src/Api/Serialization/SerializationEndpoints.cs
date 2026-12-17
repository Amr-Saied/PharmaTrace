using Microsoft.AspNetCore.Http.HttpResults;
using PharmaTrace.Api.Catalog;
using PharmaTrace.Api.Identity;
using PharmaTrace.Api.Validation;
using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Serialization;

namespace PharmaTrace.Api.Serialization;

internal static class SerializationEndpoints
{
    public static void MapSerializationEndpoints(this IEndpointRouteBuilder api)
    {
        var batch = api.MapGroup("/batches/{id:guid}").WithTags("Serialization");
        batch.MapGet("/boxes", ListBoxesAsync).Validate<BoxListRequest>();
        batch.MapGet("/progress", GetProgressAsync);
        batch.MapPost("/start", StartProductionAsync).RequireAuthorization(Policies.FactoryOperator);
    }

    private static async Task<Results<Ok<BatchDto>, ProblemHttpResult>> StartProductionAsync(
        Guid id, SerializationService service, CancellationToken cancellationToken) =>
        CatalogEndpoints.ToResponse(await service.StartProductionAsync(id, cancellationToken));

    private static async Task<Results<Ok<ProgressDto>, ProblemHttpResult>> GetProgressAsync(
        Guid id, ProductionLineService line, CancellationToken cancellationToken) =>
        await line.GetProgressAsync(id, cancellationToken) is { } progress
            ? TypedResults.Ok(progress)
            : CatalogEndpoints.NotFound();

    private static async Task<Results<Ok<Page<BoxDto>>, ProblemHttpResult>> ListBoxesAsync(
        Guid id, [AsParameters] BoxListRequest request, SerializationService service,
        CancellationToken cancellationToken) =>
        await service.ListBoxesAsync(id, request, cancellationToken) is { } page
            ? TypedResults.Ok(page)
            : CatalogEndpoints.NotFound();
}
