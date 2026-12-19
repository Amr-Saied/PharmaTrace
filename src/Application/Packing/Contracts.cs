using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Application.Packing;

/// <param name="PalletId">The pallet that has the carton, or null.</param>
/// <param name="ShipmentId">The shipment that holds the carton now, or null.</param>
public sealed record CartonDto(
    Guid Id, string Sscc, UnitStatus Status, Guid LocationId, string LocationName,
    Guid? BatchId, string? ProductName, string? BatchNumber, DateOnly? ExpiryDate,
    int BoxCount, int? Capacity, DateTimeOffset OpenedAt, DateTimeOffset? ClosedAt,
    Guid? PalletId, Guid? ShipmentId);

public sealed record OpenCartonRequest(Guid LocationId);

/// <param name="Code">What the scanner sent, or a serial typed by hand.</param>
public sealed record ScanRequest(string Code);

/// <param name="PalletId">Only the cartons on this pallet.</param>
public sealed record CartonListRequest(
    Guid? LocationId, UnitStatus? Status, Guid? PalletId = null, int Page = 1, int PageSize = 20)
    : IPageRequest;

public enum ScanRefusal
{
    UnreadableCode,
    UnknownBox,
    NotChecked,
    Bad,
    AlreadyInThisCarton,
    InAnotherCarton,
    OtherBatch,
    CartonFull,
    CartonNotOpen,
}

/// <summary>A refused scan is a normal answer, not an error: the screen shows it in red.</summary>
public sealed record ScanResultDto(bool Accepted, ScanRefusal? Refusal, string Message, string? Serial, CartonDto Carton);

public enum PackingStatus
{
    Done,
    NotFound,
    NotOwnLocation,
    NoGs1Prefix,
    Empty,
    NotOpen,
    ChangedByAnother,
}

public sealed record PackingResult<T>(PackingStatus Status, T? Value = default);

/// <summary>Every read is limited to the cartons of the current user's company. The Admin sees all.</summary>
public interface IPackingStore
{
    Task<Page<LogisticUnit>> ListAsync(CartonListRequest request, CancellationToken cancellationToken);

    Task<Page<LogisticUnit>> ListPalletsAsync(PalletListRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListCartonIdsAsync(Guid palletId, CancellationToken cancellationToken);

    Task<LogisticUnit?> FindAsync(UnitType type, Guid unitId, CancellationToken cancellationToken);

    Task<LogisticUnit?> FindBySsccAsync(string sscc, CancellationToken cancellationToken);

    Task<string?> FindSsccAsync(Guid unitId, CancellationToken cancellationToken);

    /// <summary>The next number from a database sequence. Two requests never get the same one.</summary>
    Task<long> NextSsccNumberAsync(CancellationToken cancellationToken);

    void Add(LogisticUnit unit);

    Task<SaveStatus> SaveAsync(CancellationToken cancellationToken);

    /// <summary>Saves the changes, then runs the extra work, in one transaction.</summary>
    Task<SaveStatus> SaveAsync(Func<CancellationToken, Task> alsoInTheTransaction, CancellationToken cancellationToken);

    /// <summary>Forgets the changes that are not saved, so the next read comes from the database.</summary>
    void Forget();
}
