using PharmaTrace.Domain.Catalog;

namespace PharmaTrace.Domain.Tests.Catalog;

public class GtinTests
{
    [Theory]
    [InlineData("09506000134352")] // The example from GS1.
    [InlineData("9506000134352")] // The same code, as a normal barcode shows it.
    [InlineData(" 9506000134352 ")]
    public void A_correct_code_is_saved_with_14_digits(string gtin) =>
        Assert.Equal("09506000134352", Gtin.Normalize(gtin));

    [Theory]
    [InlineData("09506000134353")] // Wrong last digit.
    [InlineData("09506000134532")] // Two digits changed places.
    [InlineData("506000134352")]
    [InlineData("009506000134352")]
    [InlineData("0950600013435X")]
    [InlineData("")]
    [InlineData(null)]
    public void A_wrong_code_is_refused(string? gtin) => Assert.Null(Gtin.Normalize(gtin));
}
