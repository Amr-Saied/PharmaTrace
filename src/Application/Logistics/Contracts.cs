using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Logistics;

namespace PharmaTrace.Application.Logistics;

/// <param name="Number">For people, for example SH-1042.</param>
/// <param name="CartonCount">Only loose cartons, not the ones on a pallet.</param>
/// <param name="IsIncoming">It comes to the company of the current user.</param>
public sealed record ShipmentDto(
    Guid Id, string Number, ShipmentStatus Status, Guid FromLocationId, PlaceDto From, PlaceDto To,
    int PalletCount, int CartonCount, DateTimeOffset CreatedAt, DateTimeOffset? ShippedAt,
    DateTimeOffset? CancelledAt, int ArrivedPalletCount, int ArrivedCartonCount, DateTimeOffset? ReceivedAt,
    bool IsIncoming);

/// <param name="IsLate">It arrived after the destination finished.</param>
public sealed record ShipmentUnitDto(
    Guid Id, string Sscc, bool IsPallet, int CartonCount, int BoxCount, DateTimeOffset? ArrivedAt, bool IsLate);

/// <summary>A scanned unit that is not in the shipment.</summary>
public sealed record ShipmentExtraDto(string Sscc, DateTimeOffset ScannedAt);

public sealed record NoticeDto(
    Guid Id, NoticeType Type, Guid ShipmentId, string ShipmentNumber, DateTimeOffset HappenedAt);

public sealed record CreateShipmentRequest(Guid FromLocationId, Guid ToLocationId);

public enum ShipmentDirection
{
    /// <summary>My company sends it.</summary>
    Outgoing,

    /// <summary>It comes to my company.</summary>
    Incoming,
}

public sealed record ShipmentListRequest(
    ShipmentStatus? Status, ShipmentDirection? Direction = null, int Page = 1, int PageSize = 20) : IPageRequest;

public sealed record ShipmentExtraListRequest(int Page = 1, int PageSize = 20) : IPageRequest;

public sealed record NoticeListRequest(int Page = 1, int PageSize = 20) : IPageRequest;

public sealed record ShipmentUnitListRequest(int Page = 1, int PageSize = 20) : IPageRequest;

/// <param name="Code">The SSCC code on the label of a pallet or carton.</param>
public sealed record ShipmentScanRequest(string Code);

public enum ShipmentScanRefusal
{
    UnreadableCode,
    UnknownUnit,
    UnitOpen,
    OnPallet,
    AlreadyInThisShipment,
    InAnotherShipment,
    InTransit,
    OtherPlace,
    Expired,
    ShipmentNotDraft,
}

/// <summary>A refused unit is a normal answer, not an error: the screen shows it in red.</summary>
public sealed record ShipmentScanResultDto(
    bool Accepted, ShipmentScanRefusal? Refusal, string Message, string? Sscc, ShipmentDto Shipment);

public enum ArrivalRefusal
{
    UnreadableCode,

    /// <summary>The scan is saved in the report of differences.</summary>
    NotInShipment,
    OnPallet,
    AlreadyArrived,

    /// <summary>It has not left yet, it was cancelled, or everything arrived.</summary>
    NothingExpected,
}

public sealed record ArrivalResultDto(
    bool Accepted, bool IsLate, ArrivalRefusal? Refusal, string Message, string? Sscc, ShipmentDto Shipment);

public enum ShipmentResultStatus
{
    Done,
    NotFound,
    NotOwnLocation,
    NotAllowedDestination,
    NotDraft,
    Empty,
    Expired,
    ChangedByAnother,
    NotDestination,
    NothingArrived,
    NotOnTheWay,
}

/// <param name="Detail">For Expired: the batch numbers.</param>
public sealed record ShipmentResult<T>(ShipmentResultStatus Status, T? Value = default, string? Detail = null);

/// <summary>Every read is limited to the shipments that the current user's company may see.</summary>
public interface IShipmentStore
{
    /// <param name="companyId">The company that the direction is about.</param>
    Task<Page<Shipment>> ListAsync(
        ShipmentListRequest request, Guid? companyId, CancellationToken cancellationToken);

    Task<Shipment?> FindAsync(Guid shipmentId, CancellationToken cancellationToken);

    Task<long?> FindNumberAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>The newest scan comes first.</summary>
    Task<Page<ShipmentUnit>> ListUnitsAsync(
        Guid shipmentId, ShipmentUnitListRequest request, CancellationToken cancellationToken);

    Task<List<ShipmentUnit>> LoadUnitsAsync(Guid shipmentId, CancellationToken cancellationToken);

    Task<ShipmentUnit?> FindUnitAsync(Guid shipmentId, Guid unitId, CancellationToken cancellationToken);

    /// <summary>The next number from a database sequence. Two requests never get the same one.</summary>
    Task<long> NextNumberAsync(CancellationToken cancellationToken);

    Task<bool> HasExtraAsync(Guid shipmentId, string sscc, CancellationToken cancellationToken);

    Task<Page<ShipmentExtraDto>> ListExtrasAsync(
        Guid shipmentId, ShipmentExtraListRequest request, CancellationToken cancellationToken);

    void Add(ShipmentExtra extra);

    void Add(Shipment shipment);

    void Add(ShipmentUnit unit);

    void Remove(ShipmentUnit unit);

    Task<SaveStatus> SaveAsync(CancellationToken cancellationToken);

    /// <summary>Forgets the changes that are not saved, so the next read comes from the database.</summary>
    void Forget();
}
