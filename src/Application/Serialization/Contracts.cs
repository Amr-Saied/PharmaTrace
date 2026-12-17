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

public sealed record ProgressDto(int Good, int Bad, int Waiting);

public sealed record WaitingBatchDto(
    Guid BatchId, Guid ProductId, string ProductName, string BatchNumber, int Waiting);

/// <summary>The message that the line sends for each box.</summary>
public sealed record BoxCheck(Guid ProductId, string Serial, bool IsGood, DateTimeOffset CheckedAt);

/// <summary>Tells open screens that the boxes of a batch changed.</summary>
public interface IProductionNotifier
{
    void BatchChanged(Guid batchId, Guid productId);
}

/// <summary>Every read is limited to the boxes of the current user's factory. The Admin sees all.</summary>
public interface IBoxStore
{
    Task<Page<BoxRow>> ListAsync(Guid batchId, BoxListRequest request, CancellationToken cancellationToken);

    /// <summary>Batches with boxes that have no result yet, oldest first.</summary>
    Task<IReadOnlyList<(Guid BatchId, int Waiting)>> CountWaitingAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<BoxRow>> ListWaitingAsync(
        Guid batchId, long afterId, int count, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<BoxStatus, int>> CountByStatusAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>The only read without the company limit, because a machine sends the message.</summary>
    Task<Box?> FindForLineAsync(Guid productId, string serial, CancellationToken cancellationToken);

    Task<SaveStatus> SaveAsync(CancellationToken cancellationToken);

    /// <summary>Saves the boxes and all other waiting changes together, or nothing.</summary>
    Task<SaveStatus> SaveWithBoxesAsync(
        Guid productId, Guid batchId, IReadOnlyCollection<string> serials, CancellationToken cancellationToken);
}
