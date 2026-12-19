using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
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
        read.MapGet("/notices", ListNoticesAsync).Validate<NoticeListRequest>();
        read.MapGet("/{id:guid}/extras", ListExtrasAsync).Validate<ShipmentExtraListRequest>();
        read.MapGet("/{id:guid}/units", ListUnitsAsync).Validate<ShipmentUnitListRequest>();

        var company = api.MapGroup("/shipments").WithTags("Logistics").RequireAuthorization(Policies.CompanyUser);
        company.MapGet("/destinations", ListDestinationsAsync).Validate<DestinationListRequest>();
        company.MapPost("", CreateAsync).Validate<CreateShipmentRequest>();
        company.MapPost("/{id:guid}/scans", ScanAsync).Validate<ShipmentScanRequest>();
        company.MapDelete("/{id:guid}/units/{unitId:guid}", RemoveAsync);
        company.MapPost("/{id:guid}/ship", ShipAsync);
        company.MapPost("/{id:guid}/cancel", CancelAsync);
        company.MapPost("/{id:guid}/arrivals", ScanArrivalAsync).Validate<ShipmentScanRequest>();
        company.MapPost("/{id:guid}/receive", ReceiveAsync);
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

    private static async Task<Results<Ok<ArrivalResultDto>, ProblemHttpResult>> ScanArrivalAsync(
        Guid id, ShipmentScanRequest request, ReceivingService service, CancellationToken cancellationToken) =>
        ToResponse(await service.ScanAsync(id, request, cancellationToken));

    /// <param name="key">One new key for each click. The same key again does not receive twice.</param>
    private static async Task<Results<Ok<ShipmentDto>, ProblemHttpResult>> ReceiveAsync(
        Guid id, [FromHeader(Name = "Idempotency-Key")] Guid key, ReceivingService service,
        CancellationToken cancellationToken) =>
        ToResponse(await service.ReceiveAsync(id, key, cancellationToken));

    private static async Task<Results<Ok<Page<ShipmentExtraDto>>, ProblemHttpResult>> ListExtrasAsync(
        Guid id, [AsParameters] ShipmentExtraListRequest request, ReceivingService service,
        CancellationToken cancellationToken) =>
        ToResponse(await service.ListExtrasAsync(id, request, cancellationToken));

    private static async Task<Ok<Page<NoticeDto>>> ListNoticesAsync(
        [AsParameters] NoticeListRequest request, INoticeStore notices, CancellationToken cancellationToken) =>
        TypedResults.Ok(await notices.ListAsync(request, cancellationToken));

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
        ShipmentResultStatus.NotDestination =>
            Problem(StatusCodes.Status403Forbidden, "Only the destination can receive this shipment."),
        ShipmentResultStatus.NothingArrived => Conflict("Nothing is scanned yet. Scan at least one pallet or carton."),
        ShipmentResultStatus.NotOnTheWay => Conflict("This shipment is not on the way, or a colleague finished it."),
        _ => throw new InvalidOperationException($"No answer for {result.Status}."),
    };

    private static ProblemHttpResult Conflict(string title) => Problem(StatusCodes.Status409Conflict, title);

    private static ProblemHttpResult Problem(int status, string title) =>
        TypedResults.Problem(title: title, statusCode: status);
}
