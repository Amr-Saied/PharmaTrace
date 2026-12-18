using Microsoft.AspNetCore.Http.HttpResults;
using PharmaTrace.Api.Identity;
using PharmaTrace.Api.Validation;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Application.Logistics;

namespace PharmaTrace.Api.Logistics;

internal static class ShipmentEndpoints
{
    public static void MapShipmentEndpoints(this IEndpointRouteBuilder api)
    {
        // The database filter limits these to the user's own company. The Admin sees all, but cannot send.
        var read = api.MapGroup("/shipments").WithTags("Logistics");
        read.MapGet("", ListAsync).Validate<ShipmentListRequest>();
        read.MapGet("/{id:guid}", GetAsync);
        read.MapGet("/{id:guid}/units", ListUnitsAsync).Validate<ShipmentUnitListRequest>();

        var company = api.MapGroup("/shipments").WithTags("Logistics").RequireAuthorization(Policies.CompanyUser);
        company.MapGet("/destinations", ListDestinationsAsync).Validate<DestinationListRequest>();
        company.MapPost("", CreateAsync).Validate<CreateShipmentRequest>();
        company.MapPost("/{id:guid}/scans", ScanAsync).Validate<ShipmentScanRequest>();
        company.MapDelete("/{id:guid}/units/{unitId:guid}", RemoveAsync);
        company.MapPost("/{id:guid}/ship", ShipAsync);
        company.MapPost("/{id:guid}/cancel", CancelAsync);
    }

    private static async Task<Ok<Page<ShipmentDto>>> ListAsync(
        [AsParameters] ShipmentListRequest request, ShipmentService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(request, cancellationToken));

    private static async Task<Results<Ok<ShipmentDto>, ProblemHttpResult>> GetAsync(
        Guid id, ShipmentService service, CancellationToken cancellationToken) =>
        ToResponse(await service.GetAsync(id, cancellationToken));

    private static async Task<Results<Ok<Page<ShipmentUnitDto>>, ProblemHttpResult>> ListUnitsAsync(
        Guid id, [AsParameters] ShipmentUnitListRequest request, ShipmentService service,
        CancellationToken cancellationToken) =>
        ToResponse(await service.ListUnitsAsync(id, request, cancellationToken));

    private static async Task<Ok<Page<DestinationDto>>> ListDestinationsAsync(
        [AsParameters] DestinationListRequest request, IShippingPlaces places, CancellationToken cancellationToken) =>
        TypedResults.Ok(await places.ListDestinationsAsync(request, cancellationToken));

    private static async Task<Results<Ok<ShipmentDto>, ProblemHttpResult>> CreateAsync(
        CreateShipmentRequest request, ShipmentService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CreateAsync(request, cancellationToken));

    private static async Task<Results<Ok<ShipmentScanResultDto>, ProblemHttpResult>> ScanAsync(
        Guid id, ShipmentScanRequest request, ShipmentService service, CancellationToken cancellationToken) =>
        ToResponse(await service.ScanAsync(id, request, cancellationToken));

    private static async Task<Results<Ok<ShipmentDto>, ProblemHttpResult>> RemoveAsync(
        Guid id, Guid unitId, ShipmentService service, CancellationToken cancellationToken) =>
        ToResponse(await service.RemoveAsync(id, unitId, cancellationToken));

    private static async Task<Results<Ok<ShipmentDto>, ProblemHttpResult>> ShipAsync(
        Guid id, ShipmentService service, CancellationToken cancellationToken) =>
        ToResponse(await service.ShipAsync(id, cancellationToken));

    private static async Task<Results<Ok<ShipmentDto>, ProblemHttpResult>> CancelAsync(
        Guid id, ShipmentService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CancelAsync(id, cancellationToken));

    private static Results<Ok<T>, ProblemHttpResult> ToResponse<T>(ShipmentResult<T> result) => result.Status switch
    {
        ShipmentResultStatus.Done => TypedResults.Ok(result.Value),
        ShipmentResultStatus.NotFound => Problem(StatusCodes.Status404NotFound, "Not found"),
        ShipmentResultStatus.NotOwnLocation => Conflict("Choose a location of your own company."),
        ShipmentResultStatus.NotAllowedDestination => Conflict("Your company cannot send to this place."),
        ShipmentResultStatus.NotDraft => Conflict("This shipment was sent or cancelled. It cannot change."),
        ShipmentResultStatus.Empty => Conflict("The shipment is empty. Scan at least one pallet or carton."),
        ShipmentResultStatus.Expired => Conflict($"Expired: batch {result.Detail}. Remove it, then send."),
        ShipmentResultStatus.ChangedByAnother => Conflict("Another user just changed this shipment. Try again."),
        _ => throw new InvalidOperationException($"No answer for {result.Status}."),
    };

    private static ProblemHttpResult Conflict(string title) => Problem(StatusCodes.Status409Conflict, title);

    private static ProblemHttpResult Problem(int status, string title) =>
        TypedResults.Problem(title: title, statusCode: status);
}
