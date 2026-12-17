using FluentValidation;

namespace PharmaTrace.Application.Common;

public interface IPageRequest
{
    int Page { get; }

    int PageSize { get; }
}

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);

public abstract class PageRequestValidator<T> : AbstractValidator<T>
    where T : IPageRequest
{
    protected PageRequestValidator()
    {
        RuleFor(request => request.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(request => request.PageSize).InclusiveBetween(1, 100);
    }
}
