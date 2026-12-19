using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Logistics;

namespace PharmaTrace.Application.Logistics;

/// <summary>Turns shipments into the answers of the API, with the names of their places.</summary>
public sealed class ShipmentViews(IShippingPlaces places, ICurrentUser currentUser)
{
    public static string NumberText(long? number) => $"SH-{number}";

    public async Task<ShipmentDto> ToDtoAsync(Shipment shipment, CancellationToken cancellationToken) =>
        (await ToDtosAsync([shipment], cancellationToken)).Single();

    public async Task<IReadOnlyList<ShipmentDto>> ToDtosAsync(
        IReadOnlyList<Shipment> shipments, CancellationToken cancellationToken)
    {
        var names = await places.GetAsync(
            [.. shipments.SelectMany(shipment => new[] { shipment.FromLocationId, shipment.ToLocationId }).Distinct()],
            cancellationToken);
        return
        [
            .. shipments.Select(shipment => new ShipmentDto(
                shipment.Id, NumberText(shipment.Number), shipment.Status, shipment.FromLocationId,
                names[shipment.FromLocationId], names[shipment.ToLocationId], shipment.PalletCount,
                shipment.CartonCount, shipment.CreatedAt, shipment.ShippedAt, shipment.CancelledAt,
                shipment.ArrivedPalletCount, shipment.ArrivedCartonCount, shipment.ReceivedAt,
                shipment.ToCompanyId == currentUser.CompanyId)),
        ];
    }
}
