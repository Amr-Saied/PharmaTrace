using Microsoft.AspNetCore.Http.HttpResults;
using PharmaTrace.Api.Identity;
using PharmaTrace.Api.Validation;
using PharmaTrace.Application.Catalog;
using PharmaTrace.Application.Common;

namespace PharmaTrace.Api.Catalog;

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder api)
    {
        // The database filter limits these to the user's own factory. The Admin sees all, but cannot change them.
        var read = api.MapGroup("").WithTags("Catalog");
        read.MapGet("/products", ListProductsAsync).Validate<ProductListRequest>();
        read.MapGet("/products/{id:guid}", GetProductAsync);
        read.MapGet("/batches", ListBatchesAsync).Validate<BatchListRequest>();
        read.MapGet("/batches/{id:guid}", GetBatchAsync);

        var factory = api.MapGroup("").WithTags("Catalog").RequireAuthorization(Policies.FactoryOperator);
        factory.MapPost("/products", CreateProductAsync).Validate<SaveProductRequest>();
        factory.MapPut("/products/{id:guid}", ChangeProductAsync).Validate<SaveProductRequest>();
        factory.MapPost("/batches", CreateBatchAsync).Validate<CreateBatchRequest>();
        factory.MapPut("/batches/{id:guid}", ChangeBatchAsync).Validate<ChangeBatchRequest>();
        factory.MapPost("/batches/{id:guid}/cancel", CancelBatchAsync);
    }

    private static async Task<Ok<Page<ProductDto>>> ListProductsAsync(
        [AsParameters] ProductListRequest request, CatalogService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListProductsAsync(request, cancellationToken));

    private static async Task<Results<Ok<ProductDto>, ProblemHttpResult>> GetProductAsync(
        Guid id, CatalogService service, CancellationToken cancellationToken) =>
        ToResponse(await service.GetProductAsync(id, cancellationToken));

    private static async Task<Ok<Page<BatchDto>>> ListBatchesAsync(
        [AsParameters] BatchListRequest request, ICatalogStore store, CancellationToken cancellationToken) =>
        TypedResults.Ok(await store.ListBatchesAsync(request, cancellationToken));

    private static async Task<Results<Ok<BatchDetailsDto>, ProblemHttpResult>> GetBatchAsync(
        Guid id, ICatalogStore store, CancellationToken cancellationToken) =>
        await store.FindBatchDetailsAsync(id, cancellationToken) is { } batch ? TypedResults.Ok(batch) : NotFound();

    private static async Task<Results<Ok<ProductDto>, ProblemHttpResult>> CreateProductAsync(
        SaveProductRequest request, CatalogService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CreateProductAsync(request, cancellationToken));

    private static async Task<Results<Ok<ProductDto>, ProblemHttpResult>> ChangeProductAsync(
        Guid id, SaveProductRequest request, CatalogService service, CancellationToken cancellationToken) =>
        ToResponse(await service.ChangeProductAsync(id, request, cancellationToken));

    private static async Task<Results<Ok<BatchDto>, ProblemHttpResult>> CreateBatchAsync(
        CreateBatchRequest request, CatalogService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CreateBatchAsync(request, cancellationToken));

    private static async Task<Results<Ok<BatchDto>, ProblemHttpResult>> ChangeBatchAsync(
        Guid id, ChangeBatchRequest request, CatalogService service, CancellationToken cancellationToken) =>
        ToResponse(await service.ChangeBatchAsync(id, request, cancellationToken));

    private static async Task<Results<Ok<BatchDto>, ProblemHttpResult>> CancelBatchAsync(
        Guid id, CatalogService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CancelBatchAsync(id, cancellationToken));

    public static Results<Ok<T>, ProblemHttpResult> ToResponse<T>(CatalogResult<T> result) => result.Status switch
    {
        CatalogStatus.Done => TypedResults.Ok(result.Value),
        CatalogStatus.NotFound => NotFound(),
        CatalogStatus.AlreadyExists => Conflict(typeof(T) == typeof(ProductDto)
            ? "Another product already has this GTIN."
            : "This product already has a batch with this number."),
        CatalogStatus.ChangedByAnother => Conflict("Another user just changed this. Load the page again, then try again."),
        CatalogStatus.GtinIsFixed => Conflict("The GTIN cannot change, because this product already had a batch."),
        CatalogStatus.BatchIsFixed => Conflict("This batch cannot change, because it is cancelled or its production started."),
        CatalogStatus.BatchIsExpired => Conflict("This batch is expired. Change its expiry date before you start."),
        CatalogStatus.SerialExists => Conflict("The serial numbers could not be saved. Nothing changed. Try again."),
        _ => throw new InvalidOperationException($"No answer for {result.Status}."),
    };

    public static ProblemHttpResult NotFound() =>
        TypedResults.Problem(title: "Not found", statusCode: StatusCodes.Status404NotFound);

    private static ProblemHttpResult Conflict(string title) =>
        TypedResults.Problem(title: title, statusCode: StatusCodes.Status409Conflict);
}
