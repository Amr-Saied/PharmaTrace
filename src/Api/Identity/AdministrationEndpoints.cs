using Microsoft.AspNetCore.Http.HttpResults;
using PharmaTrace.Api.Validation;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;

namespace PharmaTrace.Api.Identity;

internal static class AdministrationEndpoints
{
    public static void MapAdministrationEndpoints(this IEndpointRouteBuilder api)
    {
        // Every signed-in user can read these, but the database filter gives them only their own company.
        var read = api.MapGroup("").WithTags("Identity");
        read.MapGet("/companies", ListCompaniesAsync).Validate<CompanyListRequest>();
        read.MapGet("/companies/{id:guid}", GetCompanyAsync);
        read.MapGet("/locations", ListLocationsAsync).Validate<LocationListRequest>();

        var admin = api.MapGroup("").WithTags("Identity").RequireAuthorization(Policies.Admin);
        admin.MapPost("/companies", CreateCompanyAsync).Validate<CreateCompanyRequest>();
        admin.MapPut("/companies/{id:guid}/active", SetCompanyActiveAsync);
        admin.MapPut("/companies/{id:guid}/gs1-prefix", SetGs1PrefixAsync).Validate<SetGs1PrefixRequest>();
        admin.MapPost("/locations", CreateLocationAsync).Validate<CreateLocationRequest>();
        admin.MapGet("/users", ListUsersAsync).Validate<UserListRequest>();
        admin.MapPost("/users", CreateUserAsync).Validate<CreateUserRequest>();
        admin.MapPut("/users/{id:guid}/active", SetUserActiveAsync);
        admin.MapPost("/users/{id:guid}/reset-password", ResetPasswordAsync);
    }

    private static async Task<Ok<Page<CompanyDto>>> ListCompaniesAsync(
        [AsParameters] CompanyListRequest request, IAdministrationStore store, CancellationToken cancellationToken) =>
        TypedResults.Ok(await store.ListCompaniesAsync(request, cancellationToken));

    private static async Task<Results<Ok<CompanyDto>, ProblemHttpResult>> GetCompanyAsync(
        Guid id, IAdministrationStore store, CancellationToken cancellationToken)
    {
        var company = await store.FindCompanyAsync(id, cancellationToken);

        return company is null
            ? Problem(AdministrationStatus.NotFound, "")
            : TypedResults.Ok(new CompanyDto(company.Id, company.Name, company.Type, company.IsActive, company.Gs1Prefix));
    }

    private static async Task<Ok<Page<LocationDto>>> ListLocationsAsync(
        [AsParameters] LocationListRequest request, IAdministrationStore store, CancellationToken cancellationToken) =>
        TypedResults.Ok(await store.ListLocationsAsync(request, cancellationToken));

    private static async Task<Ok<Page<UserDto>>> ListUsersAsync(
        [AsParameters] UserListRequest request, IAdministrationStore store, CancellationToken cancellationToken) =>
        TypedResults.Ok(await store.ListUsersAsync(request, cancellationToken));

    private static async Task<Results<Ok<CompanyDto>, ProblemHttpResult>> CreateCompanyAsync(
        CreateCompanyRequest request, AdministrationService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CreateCompanyAsync(request, cancellationToken),
            "Another company already has this name.");

    private static async Task<Results<Ok<CompanyDto>, ProblemHttpResult>> SetCompanyActiveAsync(
        Guid id, SetActiveRequest request, AdministrationService service, CancellationToken cancellationToken) =>
        ToResponse(await service.SetCompanyActiveAsync(id, request.IsActive, cancellationToken));

    private static async Task<Results<Ok<CompanyDto>, ProblemHttpResult>> SetGs1PrefixAsync(
        Guid id, SetGs1PrefixRequest request, AdministrationService service, CancellationToken cancellationToken) =>
        ToResponse(await service.SetGs1PrefixAsync(id, request.Gs1Prefix, cancellationToken),
            "Another company already has this GS1 prefix.");

    private static async Task<Results<Ok<LocationDto>, ProblemHttpResult>> CreateLocationAsync(
        CreateLocationRequest request, AdministrationService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CreateLocationAsync(request, cancellationToken),
            "Another location already has this GLN.");

    private static async Task<Results<Ok<TemporaryPasswordDto>, ProblemHttpResult>> CreateUserAsync(
        CreateUserRequest request, AdministrationService service, CancellationToken cancellationToken) =>
        ToResponse(await service.CreateUserAsync(request, cancellationToken),
            "Another user already has this email.");

    private static async Task<Results<Ok<UserDto>, ProblemHttpResult>> SetUserActiveAsync(
        Guid id, SetActiveRequest request, AdministrationService service, CancellationToken cancellationToken) =>
        ToResponse(await service.SetUserActiveAsync(id, request.IsActive, cancellationToken));

    private static async Task<Results<Ok<TemporaryPasswordDto>, ProblemHttpResult>> ResetPasswordAsync(
        Guid id, AdministrationService service, CancellationToken cancellationToken) =>
        ToResponse(await service.ResetPasswordAsync(id, cancellationToken));

    private static Results<Ok<T>, ProblemHttpResult> ToResponse<T>(
        AdministrationResult<T> result, string alreadyExists = "This value already exists.") =>
        result.Status is AdministrationStatus.Done
            ? TypedResults.Ok(result.Value)
            : Problem(result.Status, alreadyExists);

    private static ProblemHttpResult Problem(AdministrationStatus status, string alreadyExists) => status switch
    {
        AdministrationStatus.NotFound => TypedResults.Problem(
            title: "Not found", statusCode: StatusCodes.Status404NotFound),
        AdministrationStatus.AlreadyExists => TypedResults.Problem(
            title: alreadyExists, statusCode: StatusCodes.Status409Conflict),
        AdministrationStatus.CompanyNotActive => TypedResults.Problem(
            title: "This company is not active. Activate it first.", statusCode: StatusCodes.Status409Conflict),
        AdministrationStatus.NotAllowed => TypedResults.Problem(
            title: "You cannot do this to your own account.", statusCode: StatusCodes.Status409Conflict),
        AdministrationStatus.NotAFactory => TypedResults.Problem(
            title: "Only a factory has a GS1 prefix.", statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"No answer for {status}."),
    };
}
