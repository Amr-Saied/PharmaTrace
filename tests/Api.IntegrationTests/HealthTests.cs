using System.Net;
using System.Text.Json;

namespace PharmaTrace.Api.IntegrationTests;

public sealed class HealthTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Ready_follows_the_real_state_of_the_services()
    {
        var token = TestContext.Current.CancellationToken;
        using var client = api.CreateClient();

        using var allRunning = await client.GetAsync("/health/ready", token);
        Assert.Equal(HttpStatusCode.OK, allRunning.StatusCode);

        // This test owns the containers, so stopping Redis affects no other test.
        await api.Redis.StopAsync(token);

        using var redisDown = await client.GetAsync("/health/ready", token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, redisDown.StatusCode);

        using var body = JsonDocument.Parse(await redisDown.Content.ReadAsStringAsync(token));
        var services = body.RootElement.GetProperty("services");
        Assert.Equal("Unhealthy", services.GetProperty("redis").GetString());
        Assert.Equal("Healthy", services.GetProperty("sqlserver").GetString());
        Assert.Equal("Healthy", services.GetProperty("rabbitmq").GetString());

        // The program itself is still fine.
        using var live = await client.GetAsync("/health/live", token);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }
}
