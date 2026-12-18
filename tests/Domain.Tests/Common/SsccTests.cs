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
}
