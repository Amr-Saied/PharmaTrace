using PharmaTrace.Domain.Catalog;

namespace PharmaTrace.Domain.Tests.Catalog;

public class BatchTests
{
    private const string GtinA = "09506000134352";
    private const string GtinB = "09506000134369";
    private static readonly DateOnly Today = new(2026, 12, 17);
    private static readonly BatchDetails Good = new("B-001", new DateOnly(2028, 12, 31), 1_000);

    [Fact]
    public void The_gtin_can_change_only_before_the_first_batch()
    {
        var product = NewProduct();
        product.Change(GtinB, "New name", 50);
        Assert.Equal(GtinB, product.Gtin);

        var batch = product.AddBatch(Guid.NewGuid(), Good, Today);
        batch.Cancel();

        Assert.False(product.CanChangeGtinTo(GtinA));
        Assert.Throws<InvalidOperationException>(() => product.Change(GtinA, "New name", 50));

        product.Change(GtinB, "Better name", 24);
        Assert.Equal("Better name", product.Name);
    }

    [Fact]
    public void A_planned_batch_can_change_and_a_cancelled_one_cannot()
    {
        var batch = NewProduct().AddBatch(Guid.NewGuid(), Good, Today);
        batch.Change(Good with { PlannedQuantity = Batch.MaximumQuantity }, Today);
        Assert.Equal(100_000, batch.PlannedQuantity);

        batch.Cancel();

        Assert.Equal(BatchStatus.Cancelled, batch.Status);
        Assert.Throws<InvalidOperationException>(() => batch.Change(Good, Today));
        Assert.Throws<InvalidOperationException>(batch.Cancel);
    }

    [Fact]
    public void A_started_batch_cannot_change_cancel_or_start_again()
    {
        var batch = NewProduct().AddBatch(Guid.NewGuid(), Good, Today);

        batch.StartProduction(Today);

        Assert.Equal(BatchStatus.Active, batch.Status);
        Assert.Throws<InvalidOperationException>(() => batch.Change(Good, Today));
        Assert.Throws<InvalidOperationException>(batch.Cancel);
        Assert.Throws<InvalidOperationException>(() => batch.StartProduction(Today));
    }

    [Fact]
    public void An_expired_or_cancelled_batch_cannot_start()
    {
        var expired = NewProduct().AddBatch(Guid.NewGuid(), Good, Today);
        Assert.Throws<InvalidOperationException>(() => expired.StartProduction(Good.ExpiryDate));

        var cancelled = NewProduct().AddBatch(Guid.NewGuid(), Good, Today);
        cancelled.Cancel();
        Assert.Throws<InvalidOperationException>(() => cancelled.StartProduction(Today));
    }

    [Fact]
    public void A_batch_that_expires_tomorrow_is_allowed() =>
        Assert.Equal(Today.AddDays(1),
            NewProduct().AddBatch(Guid.NewGuid(), Good with { ExpiryDate = Today.AddDays(1) }, Today).ExpiryDate);

    public static TheoryData<BatchDetails> WrongDetails =>
    [
        Good with { ExpiryDate = Today },
        Good with { PlannedQuantity = 0 },
        Good with { PlannedQuantity = Batch.MaximumQuantity + 1 },
        Good with { BatchNumber = "" },
        Good with { BatchNumber = "B 001" },
        Good with { BatchNumber = "123456789012345678901" },
    ];

    [Theory]
    [MemberData(nameof(WrongDetails), DisableDiscoveryEnumeration = true)]
    public void Wrong_details_are_refused_and_the_product_stays_free(BatchDetails details)
    {
        var product = NewProduct();

        Assert.ThrowsAny<ArgumentException>(() => product.AddBatch(Guid.NewGuid(), details, Today));
        Assert.False(product.HasBatches);
    }

    private static Product NewProduct() => new(Guid.NewGuid(), Guid.NewGuid(), GtinA, "Demorin 250 mg", 50);
}
