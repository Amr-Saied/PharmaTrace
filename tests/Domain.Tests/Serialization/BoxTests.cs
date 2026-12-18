using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Domain.Tests.Serialization;

public class BoxTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, BoxStatus.Commissioned)]
    [InlineData(false, BoxStatus.Rejected)]
    public void The_first_result_stays(bool isGood, BoxStatus expected)
    {
        var box = new Box(Guid.NewGuid(), Guid.NewGuid(), "7KX4M9QZ2HTB");

        Assert.Equal(CheckOutcome.Recorded, box.RecordCheck(isGood, Now));
        Assert.Equal(CheckOutcome.AlreadyRecorded, box.RecordCheck(isGood, Now.AddHours(1)));
        Assert.Equal(CheckOutcome.DifferentResult, box.RecordCheck(!isGood, Now.AddHours(1)));

        Assert.Equal(expected, box.Status);
        Assert.Equal(Now, box.CheckedAt);
    }

    [Fact]
    public void Only_a_good_box_in_no_carton_goes_into_a_carton()
    {
        var carton = Guid.NewGuid();
        var box = new Box(Guid.NewGuid(), Guid.NewGuid(), "7KX4M9QZ2HTB");
        Assert.False(box.CanGoIntoCarton);

        box.RecordCheck(true, Now);
        box.PutInCarton(carton);

        Assert.Equal(carton, box.CartonId);
        Assert.Throws<InvalidOperationException>(() => box.PutInCarton(Guid.NewGuid()));
        Assert.Throws<InvalidOperationException>(() => box.TakeOutOfCarton(Guid.NewGuid()));

        box.TakeOutOfCarton(carton);
        Assert.True(box.CanGoIntoCarton);
    }

    [Fact]
    public void A_bad_box_never_goes_into_a_carton()
    {
        var box = new Box(Guid.NewGuid(), Guid.NewGuid(), "7KX4M9QZ2HTB");
        box.RecordCheck(false, Now);

        Assert.Throws<InvalidOperationException>(() => box.PutInCarton(Guid.NewGuid()));
    }
}
