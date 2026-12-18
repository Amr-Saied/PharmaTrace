using PharmaTrace.Domain.Catalog;

namespace PharmaTrace.Domain.Tests.Catalog;

public class ProductTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(Product.MaximumBoxesPerCarton)]
    public void A_carton_has_1_to_1000_boxes(int boxes)
    {
        var product = new Product(Guid.NewGuid(), Guid.NewGuid(), "09506000134352", "Demorin", boxes);
        Assert.Equal(boxes, product.BoxesPerCarton);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Product.MaximumBoxesPerCarton + 1)]
    public void Other_carton_sizes_are_refused(int boxes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Product(Guid.NewGuid(), Guid.NewGuid(), "09506000134352", "Demorin", boxes));
    }
}
