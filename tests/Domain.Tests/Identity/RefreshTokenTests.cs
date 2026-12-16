using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Domain.Tests.Identity;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_new_token_can_be_used()
    {
        var token = NewToken();

        Assert.False(token.IsRevoked);
        Assert.False(token.IsExpired(Now));
        Assert.False(token.IsExpired(Now + RefreshToken.Lifetime - TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void A_token_expires_at_the_end_of_its_lifetime()
    {
        Assert.True(NewToken().IsExpired(Now + RefreshToken.Lifetime));
    }

    private static RefreshToken NewToken() => new(Guid.NewGuid(), Guid.NewGuid(), "hash", Now);
}
