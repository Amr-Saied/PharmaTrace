using PharmaTrace.Domain.Identity;
using PharmaTrace.Domain.Logistics;
using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Domain.Tests.Logistics;

public class ShipmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Place = Guid.NewGuid();

    [Fact]
    public void A_draft_takes_units_and_then_leaves_once()
    {
        var shipment = NewShipment();
        Assert.Throws<InvalidOperationException>(() => shipment.Ship(Now));

        var unit = shipment.Add(Guid.NewGuid(), isPallet: true, Now);
        shipment.Add(Guid.NewGuid(), isPallet: false, Now);
        shipment.Remove(isPallet: false);
        Assert.True(unit.IsActive);
        Assert.Equal((1, 0), (shipment.PalletCount, shipment.CartonCount));
        Assert.Throws<InvalidOperationException>(() => shipment.Remove(isPallet: false));

        shipment.Ship(Now);
        Assert.Equal((ShipmentStatus.InTransit, Now), (shipment.Status, shipment.ShippedAt));
        Assert.Throws<InvalidOperationException>(() => shipment.Ship(Now));
        Assert.Throws<InvalidOperationException>(() => shipment.Cancel(Now));
        Assert.Throws<InvalidOperationException>(() => shipment.Add(Guid.NewGuid(), isPallet: true, Now));
        Assert.Throws<InvalidOperationException>(() => shipment.Remove(isPallet: true));
    }

    [Fact]
    public void A_cancelled_shipment_never_leaves()
    {
        var shipment = NewShipment();
        shipment.Add(Guid.NewGuid(), isPallet: true, Now);
        shipment.Cancel(Now);

        Assert.Equal((ShipmentStatus.Cancelled, Now), (shipment.Status, shipment.CancelledAt));
        Assert.Throws<InvalidOperationException>(() => shipment.Ship(Now));
    }

    [Fact]
    public void A_shipment_goes_to_another_location() =>
        Assert.Throws<ArgumentException>(() =>
            new Shipment(Guid.NewGuid(), 1001, Guid.NewGuid(), Place, Guid.NewGuid(), Place, Now));

    [Theory]
    [InlineData(CompanyType.Factory, CompanyType.Distributor)]
    [InlineData(CompanyType.Distributor, CompanyType.Pharmacy)]
    [InlineData(CompanyType.Pharmacy, null)]
    public void A_company_sends_only_to_the_next_step(CompanyType from, CompanyType? to) =>
        Assert.Equal(to, Company.SendsTo(from));

    [Fact]
    public void Only_a_closed_free_unit_goes_on_a_shipment_and_only_that_shipment_moves_it()
    {
        var shipment = Guid.NewGuid();
        var carton = NewCarton(close: false);
        Assert.Throws<InvalidOperationException>(() => carton.Reserve(shipment));

        carton.Close(Now);
        carton.Reserve(shipment);
        Assert.Throws<InvalidOperationException>(() => carton.Reserve(Guid.NewGuid()));
        Assert.Throws<InvalidOperationException>(() => carton.Ship(Guid.NewGuid()));
        Assert.Throws<InvalidOperationException>(() => NewPallet().AddCarton(carton));

        carton.Release(shipment);
        Assert.True(carton.CanGoOnShipment);

        carton.Reserve(shipment);
        carton.Ship(shipment);
        Assert.Equal(UnitStatus.InTransit, carton.Status);
        Assert.Throws<InvalidOperationException>(() => carton.Release(shipment));
    }

    [Fact]
    public void A_carton_on_a_pallet_cannot_go_alone()
    {
        var pallet = NewPallet();
        var carton = NewCarton(close: true);
        pallet.AddCarton(carton);

        Assert.Throws<InvalidOperationException>(() => carton.Reserve(Guid.NewGuid()));
    }

    [Fact]
    public void A_shipment_is_complete_or_has_differences_and_a_late_unit_does_not_change_the_history()
    {
        var shipment = NewShipment();
        var pallet = shipment.Add(Guid.NewGuid(), isPallet: true, Now);
        var carton = shipment.Add(Guid.NewGuid(), isPallet: false, Now);
        Assert.Throws<InvalidOperationException>(() => shipment.Arrive(pallet, isPallet: true, Now));

        shipment.Ship(Now);
        Assert.Throws<InvalidOperationException>(() => shipment.Receive(Now));
        shipment.Arrive(pallet, isPallet: true, Now);
        Assert.Throws<InvalidOperationException>(() => shipment.Arrive(pallet, isPallet: true, Now));

        shipment.Receive(Now);
        Assert.Equal(ShipmentStatus.ReceivedWithDifferences, shipment.Status);
        Assert.Throws<InvalidOperationException>(() => shipment.Receive(Now));

        shipment.Arrive(carton, isPallet: false, Now.AddDays(1));
        Assert.True(shipment.IsComplete);
        Assert.False(shipment.CanArrive);
        Assert.Equal((ShipmentStatus.ReceivedWithDifferences, Now), (shipment.Status, shipment.ReceivedAt));
    }

    [Fact]
    public void A_complete_shipment_is_received()
    {
        var shipment = NewShipment();
        var pallet = shipment.Add(Guid.NewGuid(), isPallet: true, Now);
        shipment.Ship(Now);
        Assert.Throws<InvalidOperationException>(() =>
            shipment.Arrive(NewShipment().Add(pallet.UnitId, isPallet: true, Now), isPallet: true, Now));
        shipment.Arrive(pallet, isPallet: true, Now);
        shipment.Receive(Now);

        Assert.Equal(ShipmentStatus.Received, shipment.Status);
        Assert.False(shipment.CanArrive);
    }

    [Fact]
    public void A_received_unit_belongs_to_its_new_company_and_can_travel_again()
    {
        var (shipment, company, place) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var carton = NewCarton(close: true);
        Assert.Throws<InvalidOperationException>(() => carton.Receive(shipment, company, place));

        carton.Reserve(shipment);
        Assert.Throws<InvalidOperationException>(() => carton.Receive(shipment, company, place));
        carton.Ship(shipment);
        Assert.Throws<InvalidOperationException>(() => carton.Receive(Guid.NewGuid(), company, place));
        carton.Receive(shipment, company, place);

        Assert.Equal((UnitStatus.Received, company, place), (carton.Status, carton.CompanyId, carton.LocationId));
        Assert.True(carton.CanGoOnShipment);
    }

    private static Shipment NewShipment() =>
        new(Guid.NewGuid(), 1001, Guid.NewGuid(), Place, Guid.NewGuid(), Guid.NewGuid(), Now);

    private static LogisticUnit NewPallet() =>
        LogisticUnit.OpenPallet(Guid.NewGuid(), "195060200000000061", Guid.NewGuid(), Place, Now);

    private static LogisticUnit NewCarton(bool close)
    {
        var carton = LogisticUnit.OpenCarton(Guid.NewGuid(), "095060200000000019", Guid.NewGuid(), Place, Now);
        carton.AddBox(Guid.NewGuid(), Guid.NewGuid(), 50);
        if (close)
        {
            carton.Close(Now);
        }

        return carton;
    }
}
