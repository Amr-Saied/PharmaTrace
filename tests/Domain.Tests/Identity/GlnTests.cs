using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Domain.Tests.Identity;

public class GlnTests
{
    // 950 is the GS1 prefix for examples, so these codes belong to no real company.
    [Theory]
    [InlineData("9506000134352")] // Check digit from the GS1 example GTIN 09506000134352.
    [InlineData("9506000000008")]
    public void A_correct_code_is_accepted(string gln) => Assert.True(Gln.IsValid(gln));

    [Theory]
    [InlineData("9506000134353")] // Wrong last digit.
    [InlineData("9506000134532")] // Two digits changed places.
    [InlineData("950600013435")]
    [InlineData("95060001343520")]
    [InlineData("950600013435X")]
    [InlineData("٩٥٠٦٠٠٠١٣٤٣٥٢")] // Arabic digits are digits, but not valid in a GLN.
    [InlineData("")]
    [InlineData(null)]
    public void A_wrong_code_is_refused(string? gln) => Assert.False(Gln.IsValid(gln));

    [Fact]
    public void A_location_cannot_have_a_wrong_code() =>
        Assert.Throws<ArgumentException>(() => new Location(Guid.NewGuid(), Guid.NewGuid(), "9506000134353", "Main"));
}
