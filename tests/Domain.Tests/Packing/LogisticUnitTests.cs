using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Domain.Tests.Packing;

public class LogisticUnitTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Product = Guid.NewGuid();
    private static readonly Guid BatchA = Guid.NewGuid();
    private static readonly Guid BatchB = Guid.NewGuid();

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
}
