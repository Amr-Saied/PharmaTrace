using FluentValidation;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Application.Serialization;

/// <param name="Code">The text for the DataMatrix, for example (01)...(17)...(10)...(21)...</param>
public sealed record BoxDto(long Id, string Serial, BoxStatus Status, string Code);

/// <param name="Serial">The first characters of a serial, or all of them.</param>
public sealed record BoxListRequest(string? Serial, int Page = 1, int PageSize = 20) : IPageRequest;

public sealed class BoxListRequestValidator : PageRequestValidator<BoxListRequest>
{
    public BoxListRequestValidator() => RuleFor(request => request.Serial).MaximumLength(SerialNumber.Length);
}

public sealed record BoxRow(long Id, string Serial, BoxStatus Status);

/// <summary>Every read is limited to the boxes of the current user's factory. The Admin sees all.</summary>
public interface IBoxStore
{
    Task<Page<BoxRow>> ListAsync(Guid batchId, BoxListRequest request, CancellationToken cancellationToken);

    /// <summary>Saves the boxes and all other waiting changes together, or nothing.</summary>
    Task<SaveStatus> SaveWithBoxesAsync(
        Guid productId, Guid batchId, IReadOnlyCollection<string> serials, CancellationToken cancellationToken);
}
