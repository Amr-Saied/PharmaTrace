using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Application.Packing;

/// <param name="ShipmentId">The shipment that holds the pallet now, or null.</param>
public sealed record PalletDto(
    Guid Id, string Sscc, UnitStatus Status, Guid LocationId, string LocationName,
    int CartonCount, DateTimeOffset OpenedAt, DateTimeOffset? ClosedAt, Guid? ShipmentId);

public sealed record OpenPalletRequest(Guid LocationId);

public sealed record PalletListRequest(Guid? LocationId, UnitStatus? Status, int Page = 1, int PageSize = 20)
    : IPageRequest;

public enum PalletScanRefusal
{
    UnreadableCode,
    UnknownCarton,
    NotACarton,
    CartonOpen,
    AlreadyOnThisPallet,
    OnAnotherPallet,
    InShipment,
    OtherPlace,
    PalletNotOpen,
}

/// <summary>A refused carton is a normal answer, not an error: the screen shows it in red.</summary>
public sealed record PalletScanResultDto(
    bool Accepted, PalletScanRefusal? Refusal, string Message, string? Sscc, PalletDto Pallet);
