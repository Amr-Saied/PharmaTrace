using PharmaTrace.Domain.Common;

namespace PharmaTrace.Domain.Tests.Common;

public class SsccTests
{
    [Fact]
    public void An_sscc_has_18_digits_and_a_correct_check_digit()
    {
        var sscc = Sscc.Create('0', "9506020", 412);

        // The digits times 3, 1, 3, 1...: 0+9+15+0+18+0+6+0...+12+1+6 = 67, and 67 + 3 = 70.
        Assert.Equal("095060200000004123", sscc);
        Assert.True(Sscc.IsValid(sscc));
    }

    [Fact]
    public void A_number_that_does_not_fit_after_the_prefix_is_refused()
    {
        // A prefix of 10 digits leaves 6 digits for the number.
        Assert.Throws<ArgumentOutOfRangeException>(() => Sscc.Create('0', "9506020123", 1_000_000));
        Assert.True(Sscc.IsValid(Sscc.Create('0', "9506020123", 999_999)));
    }

    [Theory]
    [InlineData("095060200000004123")]
    [InlineData("095060 200000 004123")]
    [InlineData("(00)095060200000004123")]
    [InlineData("]C100095060200000004123")]
    public void The_code_of_a_label_gives_the_sscc(string text)
    {
        Assert.Equal("095060200000004123", Sscc.Read(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("095060200000004124")]
    [InlineData("7KX4M9QZ2HTB")]
    [InlineData("(01)09506000134352(21)7KX4M9QZ2HTB")]
    public void Another_code_is_not_an_sscc(string text)
    {
        Assert.Null(Sscc.Read(text));
    }
}
