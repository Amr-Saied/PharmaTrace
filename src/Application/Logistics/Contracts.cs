using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Logistics;

namespace PharmaTrace.Application.Logistics;

/// <param name="Number">For people, for example SH-1042.</param>
/// <param name="CartonCount">Only loose cartons, not the ones on a pallet.</param>
public sealed record ShipmentDto(
    Guid Id, string Number, ShipmentStatus Status, Guid FromLocationId, PlaceDto From, PlaceDto To,
    int PalletCount, int CartonCount, DateTimeOffset CreatedAt, DateTimeOffset? ShippedAt,
    DateTimeOffset? CancelledAt);

public sealed record ShipmentUnitDto(Guid Id, string Sscc, bool IsPallet, int CartonCount, int BoxCount);

public sealed record CreateShipmentRequest(Guid FromLocationId, Guid ToLocationId);

public sealed record ShipmentListRequest(ShipmentStatus? Status, int Page = 1, int PageSize = 20) : IPageRequest;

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
}

/// <param name="Detail">For Expired: the batch numbers.</param>
public sealed record ShipmentResult<T>(ShipmentResultStatus Status, T? Value = default, string? Detail = null);

/// <summary>Every read is limited to the shipments that the current user's company may see.</summary>
public interface IShipmentStore
{
    Task<Page<Shipment>> ListAsync(ShipmentListRequest request, CancellationToken cancellationToken);

    Task<Shipment?> FindAsync(Guid shipmentId, CancellationToken cancellationToken);

    Task<long?> FindNumberAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>The newest scan comes first.</summary>
    Task<Page<Guid>> ListUnitIdsAsync(
        Guid shipmentId, ShipmentUnitListRequest request, CancellationToken cancellationToken);

    Task<List<ShipmentUnit>> LoadUnitsAsync(Guid shipmentId, CancellationToken cancellationToken);

    Task<ShipmentUnit?> FindUnitAsync(Guid shipmentId, Guid unitId, CancellationToken cancellationToken);

    /// <summary>The next number from a database sequence. Two requests never get the same one.</summary>
    Task<long> NextNumberAsync(CancellationToken cancellationToken);

    void Add(Shipment shipment);

    void Add(ShipmentUnit unit);

    void Remove(ShipmentUnit unit);

    Task<SaveStatus> SaveAsync(CancellationToken cancellationToken);

    /// <summary>Forgets the changes that are not saved, so the next read comes from the database.</summary>
    void Forget();
}
