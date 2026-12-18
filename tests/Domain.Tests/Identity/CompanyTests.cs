using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Domain.Tests.Identity;

public class CompanyTests
{
    [Theory]
    [InlineData("9506020")]
    [InlineData("9506020123")]
    public void A_factory_gets_a_gs1_prefix_of_7_to_10_digits(string prefix)
    {
        var factory = new Company(Guid.NewGuid(), "Factory", CompanyType.Factory);
        factory.SetGs1Prefix(prefix);
        Assert.Equal(prefix, factory.Gs1Prefix);
    }

    [Theory]
    [InlineData("950602")]
    [InlineData("95060201234")]
    [InlineData("950602A")]
    public void A_wrong_gs1_prefix_is_refused(string prefix)
    {
        var factory = new Company(Guid.NewGuid(), "Factory", CompanyType.Factory);
        Assert.Throws<ArgumentException>(() => factory.SetGs1Prefix(prefix));
    }

    [Theory]
    [InlineData(CompanyType.Distributor)]
    [InlineData(CompanyType.Pharmacy)]
    public void Only_a_factory_has_a_gs1_prefix(CompanyType type)
    {
        var company = new Company(Guid.NewGuid(), "Company", type);
        Assert.Throws<InvalidOperationException>(() => company.SetGs1Prefix("9506020"));
    }
}
