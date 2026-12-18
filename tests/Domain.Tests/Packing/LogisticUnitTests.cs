using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Domain.Tests.Packing;

public class LogisticUnitTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Product = Guid.NewGuid();
    private static readonly Guid BatchA = Guid.NewGuid();
    private static readonly Guid BatchB = Guid.NewGuid();
    private static readonly Guid Place = Guid.NewGuid();

    [Fact]
    public void The_first_box_decides_the_batch_and_the_size()
    {
        var carton = NewCarton();
        carton.AddBox(Product, BatchA, boxesPerCarton: 2);

        Assert.Equal(BatchA, carton.BatchId);
        Assert.Equal(2, carton.Capacity);
        Assert.Equal(PackRefusal.OtherBatch, carton.CheckBox(BatchB));

        carton.AddBox(Product, BatchA, boxesPerCarton: 50);
        Assert.Equal(PackRefusal.CartonFull, carton.CheckBox(BatchA));
        Assert.Throws<InvalidOperationException>(() => carton.AddBox(Product, BatchA, 2));
    }

    [Fact]
    public void An_empty_carton_takes_any_batch_again()
    {
        var carton = NewCarton();
        carton.AddBox(Product, BatchA, 2);
        carton.RemoveBox();

        Assert.Null(carton.BatchId);
        Assert.Null(carton.CheckBox(BatchB));
    }

    [Fact]
    public void Only_a_carton_with_boxes_can_close_and_then_it_cannot_change()
    {
        var carton = NewCarton();
        Assert.False(carton.CanClose);
        Assert.Throws<InvalidOperationException>(() => carton.Close(Now));

        carton.AddBox(Product, BatchA, 2);
        carton.Close(Now);

        Assert.Equal(UnitStatus.Closed, carton.Status);
        Assert.Equal(Now, carton.ClosedAt);
        Assert.Equal(PackRefusal.CartonNotOpen, carton.CheckBox(BatchA));
        Assert.Throws<InvalidOperationException>(carton.RemoveBox);
    }

    private static LogisticUnit NewCarton() =>
        LogisticUnit.OpenCarton(Guid.NewGuid(), "095060200000004123", Guid.NewGuid(), Guid.NewGuid(), Now);

    [Fact]
    public void A_pallet_takes_closed_cartons_of_different_batches_from_its_own_place()
    {
        var pallet = NewPallet();
        Assert.False(pallet.CanClose);
        var first = ClosedCarton(BatchA);
        pallet.AddCarton(first);
        pallet.AddCarton(ClosedCarton(BatchB));

        Assert.Equal(2, pallet.CartonCount);
        Assert.Equal(pallet.Id, first.ParentId);
        Assert.Throws<InvalidOperationException>(() => pallet.AddCarton(first));
        Assert.Throws<InvalidOperationException>(() => pallet.AddCarton(NewCarton()));
        Assert.Throws<InvalidOperationException>(() => pallet.AddCarton(NewPallet()));
        Assert.Throws<InvalidOperationException>(() => pallet.AddCarton(ClosedCarton(BatchA, Guid.NewGuid())));
        Assert.Throws<InvalidOperationException>(() => pallet.AddBox(Product, BatchA, 2));
    }

    [Fact]
    public void A_closed_pallet_does_not_change()
    {
        var pallet = NewPallet();
        var carton = ClosedCarton(BatchA);
        pallet.AddCarton(carton);
        pallet.RemoveCarton(carton);
        Assert.Null(carton.ParentId);
        Assert.Throws<InvalidOperationException>(() => pallet.Close(Now));

        pallet.AddCarton(carton);
        pallet.Close(Now);

        Assert.Throws<InvalidOperationException>(() => pallet.RemoveCarton(carton));
        Assert.Throws<InvalidOperationException>(() => pallet.AddCarton(ClosedCarton(BatchA)));
    }

    private static LogisticUnit NewPallet() =>
        LogisticUnit.OpenPallet(Guid.NewGuid(), "195060200000004120", Guid.NewGuid(), Place, Now);

    private static LogisticUnit ClosedCarton(Guid batch, Guid? place = null)
    {
        var carton = LogisticUnit.OpenCarton(
            Guid.NewGuid(), "095060200000004123", Guid.NewGuid(), place ?? Place, Now);
        carton.AddBox(Product, batch, 2);
        carton.Close(Now);
        return carton;
    }
}
