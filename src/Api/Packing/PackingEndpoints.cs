using Microsoft.AspNetCore.Http.HttpResults;
using PharmaTrace.Api.Identity;
using PharmaTrace.Api.Validation;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Packing;

namespace PharmaTrace.Api.Packing;

internal static class PackingEndpoints
{
    public static void MapPackingEndpoints(this IEndpointRouteBuilder api)
    {
        // The database filter limits these to the user's own company. The Admin sees all, but cannot pack.
        var read = api.MapGroup("/cartons").WithTags("Packing");
        read.MapGet("", ListAsync).Validate<CartonListRequest>();
        read.MapGet("/{id:guid}", GetAsync);

        var factory = api.MapGroup("/cartons").WithTags("Packing").RequireAuthorization(Policies.FactoryOperator);
        factory.MapPost("", OpenAsync).Validate<OpenCartonRequest>();
        factory.MapPost("/{id:guid}/scans", ScanAsync).Validate<ScanRequest>();
        factory.MapDelete("/{id:guid}/boxes/{serial}", RemoveAsync);
        factory.MapPost("/{id:guid}/close", CloseAsync);
    }

    private static async Task<Ok<Page<CartonDto>>> ListAsync(
        [AsParameters] CartonListRequest request, PackingService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(request, cancellationToken));

    private static async Task<Results<Ok<CartonDto>, ProblemHttpResult>> GetAsync(
        Guid id, PackingService service, CancellationToken cancellationToken) =>
        ToResponse(await service.GetAsync(id, cancellationToken), "carton", "box");

    private static async Task<Results<Ok<CartonDto>, ProblemHttpResult>> OpenAsync(
        OpenCartonRequest request, PackingService service, CancellationToken cancellationToken) =>
        ToResponse(await service.OpenCartonAsync(request, cancellationToken), "carton", "box");

    private static async Task<Results<Ok<ScanResultDto>, ProblemHttpResult>> ScanAsync(
        Guid id, ScanRequest request, PackingService service, CancellationToken cancellationToken) =>
        ToResponse(await service.ScanAsync(id, request, cancellationToken), "carton", "box");

    private static async Task<Results<Ok<CartonDto>, ProblemHttpResult>> RemoveAsync(
        Guid id, string serial, PackingService service, CancellationToken cancellationToken) =>
        ToResponse(await service.RemoveAsync(id, serial, cancellationToken), "carton", "box");

    private static async Task<Results<Ok<CartonDto>, ProblemHttpResult>> CloseAsync(
        Guid id, PackingService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CloseAsync(id, cancellationToken), "carton", "box");

    /// <param name="unit">"carton" or "pallet", for the text of a problem.</param>
    /// <param name="content">What goes into the unit: "box" or "carton".</param>
    internal static Results<Ok<T>, ProblemHttpResult> ToResponse<T>(
        PackingResult<T> result, string unit, string content) => result.Status switch
        {
            PackingStatus.Done => TypedResults.Ok(result.Value),
            PackingStatus.NotFound => Problem(StatusCodes.Status404NotFound, "Not found"),
            PackingStatus.NotOwnLocation => Problem(
                StatusCodes.Status409Conflict, "Choose a location of your own company."),
            PackingStatus.NoGs1Prefix => Problem(
                StatusCodes.Status409Conflict, "Your factory has no GS1 prefix yet. Ask the Admin to add it."),
            PackingStatus.Empty => Problem(StatusCodes.Status409Conflict, $"The {unit} is empty. Scan at least one {content}."),
            PackingStatus.NotOpen => Problem(StatusCodes.Status409Conflict, $"This {unit} is closed. It cannot change."),
            PackingStatus.ChangedByAnother => Problem(
                StatusCodes.Status409Conflict, $"Another user just changed this {unit}. Try again."),
            _ => throw new InvalidOperationException($"No answer for {result.Status}."),
        };

    private static ProblemHttpResult Problem(int status, string title) =>
        TypedResults.Problem(title: title, statusCode: status);
}
