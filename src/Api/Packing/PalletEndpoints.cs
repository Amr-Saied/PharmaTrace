using Microsoft.AspNetCore.Http.HttpResults;
using PharmaTrace.Api.Identity;
using PharmaTrace.Api.Validation;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Packing;

namespace PharmaTrace.Api.Packing;

internal static class PalletEndpoints
{
    public static void MapPalletEndpoints(this IEndpointRouteBuilder api)
    {
        // The same access as cartons: the own company reads, the operator of the factory changes.
        var read = api.MapGroup("/pallets").WithTags("Packing");
        read.MapGet("", ListAsync).Validate<PalletListRequest>();
        read.MapGet("/{id:guid}", GetAsync);

        var factory = api.MapGroup("/pallets").WithTags("Packing").RequireAuthorization(Policies.FactoryOperator);
        factory.MapPost("", OpenAsync).Validate<OpenPalletRequest>();
        factory.MapPost("/{id:guid}/scans", ScanAsync).Validate<ScanRequest>();
        factory.MapDelete("/{id:guid}/cartons/{cartonId:guid}", RemoveAsync);
        factory.MapPost("/{id:guid}/close", CloseAsync);
    }

    private static async Task<Ok<Page<PalletDto>>> ListAsync(
        [AsParameters] PalletListRequest request, PalletService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(request, cancellationToken));

    private static async Task<Results<Ok<PalletDto>, ProblemHttpResult>> GetAsync(
        Guid id, PalletService service, CancellationToken cancellationToken) =>
        PackingEndpoints.ToResponse(await service.GetAsync(id, cancellationToken), "pallet", "carton");

    private static async Task<Results<Ok<PalletDto>, ProblemHttpResult>> OpenAsync(
        OpenPalletRequest request, PalletService service, CancellationToken cancellationToken) =>
        PackingEndpoints.ToResponse(await service.OpenAsync(request, cancellationToken), "pallet", "carton");

    private static async Task<Results<Ok<PalletScanResultDto>, ProblemHttpResult>> ScanAsync(
        Guid id, ScanRequest request, PalletService service, CancellationToken cancellationToken) =>
        PackingEndpoints.ToResponse(await service.ScanAsync(id, request, cancellationToken), "pallet", "carton");

    private static async Task<Results<Ok<PalletDto>, ProblemHttpResult>> RemoveAsync(
        Guid id, Guid cartonId, PalletService service, CancellationToken cancellationToken) =>
        PackingEndpoints.ToResponse(await service.RemoveAsync(id, cartonId, cancellationToken), "pallet", "carton");

    private static async Task<Results<Ok<PalletDto>, ProblemHttpResult>> CloseAsync(
        Guid id, PalletService service, CancellationToken cancellationToken) =>
        PackingEndpoints.ToResponse(await service.CloseAsync(id, cancellationToken), "pallet", "carton");
}
