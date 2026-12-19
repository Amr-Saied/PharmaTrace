namespace PharmaTrace.Application.Packing;

// What the other modules may use from Packing. They never read its tables.

public enum ShippingUnitState
{
    Open,

    /// <summary>Closed, and at its location: packed there, or received there.</summary>
    Ready,
    InTransit,
}

/// <param name="PalletSscc">The pallet that has this carton, or null.</param>
/// <param name="ShipmentId">The shipment that holds it now, or null.</param>
/// <param name="BoxCount">For a pallet: the boxes in all its cartons.</param>
public sealed record ShippingUnit(
    Guid Id, string Sscc, bool IsPallet, ShippingUnitState State, Guid LocationId,
    string? PalletSscc, Guid? ShipmentId, int CartonCount, int BoxCount);

/// <summary>Cartons and pallets for shipments.</summary>
public interface IUnitShipping
{
    /// <summary>
    /// A unit of the current user's company. A carton on a pallet belongs to the company that has
    /// the pallet.
    /// </summary>
    Task<ShippingUnit?> FindBySsccAsync(string sscc, CancellationToken cancellationToken);

    /// <summary>
    /// A unit of any company. Use it only to compare it with a shipment that the user may see, and
    /// show nothing about a unit that is not in it.
    /// </summary>
    Task<ShippingUnit?> FindAnywhereAsync(string sscc, CancellationToken cancellationToken);

    /// <summary>Units of any company. Ask only for units of a shipment that the user may see.</summary>
    Task<IReadOnlyList<ShippingUnit>> ListAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken cancellationToken);

    /// <summary>The batches in these cartons and on these pallets, each one once.</summary>
    Task<IReadOnlyList<Guid>> ListBatchIdsAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken cancellationToken);

    /// <summary>
    /// Holds the unit for this shipment. It is saved with the next save. If another shipment or a
    /// pallet takes it first, that save fails. Returns false if it is not free any more.
    /// </summary>
    Task<bool> ReserveAsync(Guid unitId, Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>Gives units of a shipment free again. It is saved with the next save.</summary>
    Task ReleaseAsync(IReadOnlyCollection<Guid> unitIds, Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>The units of the shipment leave. It is saved with the next save.</summary>
    Task ShipAsync(IReadOnlyCollection<Guid> unitIds, Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>The units of the shipment belong to their new company. It is saved with the next save.</summary>
    Task ReceiveAsync(
        IReadOnlyCollection<Guid> unitIds, Guid shipmentId, Guid companyId, Guid locationId,
        CancellationToken cancellationToken);
}
