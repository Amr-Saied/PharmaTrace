using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Domain.Tests.Identity;

public class UserTests
{
    [Theory]
    [InlineData(CompanyType.Factory, Role.FactoryOperator)]
    [InlineData(CompanyType.Distributor, Role.DistributorUser)]
    [InlineData(CompanyType.Pharmacy, Role.PharmacyUser)]
    public void The_company_type_decides_the_role(CompanyType type, Role role)
    {
        var company = new Company(Guid.NewGuid(), "Company", type);
        var user = User.CreateForCompany(Guid.NewGuid(), "user@company.test", "hash", company);

        Assert.Equal(role, user.Role);
        Assert.Equal(company.Id, user.CompanyId);
    }

    [Fact]
    public void A_new_user_must_change_the_temporary_password_once()
    {
        var company = new Company(Guid.NewGuid(), "Company", CompanyType.Factory);
        var user = User.CreateForCompany(Guid.NewGuid(), "user@company.test", "hash", company);
        Assert.True(user.MustChangePassword);

        user.ChangePassword("new-hash");
        Assert.False(user.MustChangePassword);

        user.GiveTemporaryPassword("temporary-hash");
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public void An_inactive_admin_cannot_sign_in()
    {
        var admin = User.CreateAdmin(Guid.NewGuid(), "admin@pharmatrace.test", "hash");
        Assert.True(admin.CanSignIn);

        admin.SetActive(false);
        Assert.False(admin.CanSignIn);
    }

    [Fact]
    public void A_user_cannot_sign_in_when_the_company_is_not_loaded()
    {
        var company = new Company(Guid.NewGuid(), "Company", CompanyType.Factory);
        var user = User.CreateForCompany(Guid.NewGuid(), "user@company.test", "hash", company);

        Assert.False(user.CanSignIn);
    }
}
