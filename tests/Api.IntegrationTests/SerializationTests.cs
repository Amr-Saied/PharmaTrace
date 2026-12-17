using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Infrastructure.Persistence;
using static PharmaTrace.Api.IntegrationTests.Steps;

namespace PharmaTrace.Api.IntegrationTests;

[Collection(SharedApi.Name)]
public sealed class SerializationTests(ApiFixture api, ITestOutputHelper output)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Starting_a_batch_saves_50000_different_serials()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var batch = await CreateBatchAsync(factory, await CreateProductAsync(factory), quantity: 50_000);

        var watch = Stopwatch.StartNew();
        Assert.Equal(HttpStatusCode.OK, await StartAsync(factory, batch));
        output.WriteLine($"50,000 boxes in {watch.ElapsedMilliseconds} ms");

        using var scope = api.Services.CreateScope();
        var boxes = Boxes(scope).Where(box => box.BatchId == batch);
        Assert.Equal(50_000, await boxes.CountAsync(Token));
        Assert.Equal(50_000, await boxes.Select(box => box.Serial).Distinct().CountAsync(Token));
    }

    [Fact]
    public async Task Two_starts_together_create_the_boxes_only_once()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var batch = await CreateBatchAsync(factory, await CreateProductAsync(factory), quantity: 2_000);

        var statuses = await Task.WhenAll(StartAsync(factory, batch), StartAsync(factory, batch));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statuses.Order());
        using var scope = api.Services.CreateScope();
        Assert.Equal(2_000, await Boxes(scope).CountAsync(box => box.BatchId == batch, Token));
    }

    [Fact]
    public async Task A_started_batch_cannot_change_and_a_cancelled_batch_cannot_start()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var product = await CreateProductAsync(factory);
        var started = await CreateBatchAsync(factory, product, "B-1", quantity: 5);
        var cancelled = await CreateBatchAsync(factory, product, "B-2", quantity: 5);

        Assert.Equal(HttpStatusCode.OK, await StartAsync(factory, started));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            factory.PutAsJsonAsync($"/api/v1/batches/{started}", NewBatch(product), Token)));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            factory.PostAsync($"/api/v1/batches/{started}/cancel", null, Token)));

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(
            factory.PostAsync($"/api/v1/batches/{cancelled}/cancel", null, Token)));
        Assert.Equal(HttpStatusCode.Conflict, await StartAsync(factory, cancelled));
        Assert.Equal(0, (await BoxesOfAsync(factory, cancelled)).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task The_database_refuses_a_used_serial_and_saves_nothing_of_that_batch()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var product = await CreateProductAsync(factory);
        var first = await CreateBatchAsync(factory, product, "B-1");
        var second = await CreateBatchAsync(factory, product, "B-2");

        Assert.Equal(SaveStatus.Saved, await SaveBoxesAsync(product, first, "AAAAAAAAAAAA"));
        Assert.Equal(SaveStatus.AlreadyExists, await SaveBoxesAsync(product, second, "BBBBBBBBBBBB", "AAAAAAAAAAAA"));

        Assert.Equal(0, (await BoxesOfAsync(factory, second)).GetProperty("total").GetInt32());

        // Another product can have the same serial, because GTIN + serial together are unique.
        var other = await CreateProductAsync(factory);
        Assert.Equal(SaveStatus.Saved,
            await SaveBoxesAsync(other, await CreateBatchAsync(factory, other), "AAAAAAAAAAAA"));
    }

    [Fact]
    public async Task Only_the_factory_and_the_admin_see_the_boxes()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        using var otherFactory = await api.SignInFactoryAsync(admin);
        using var pharmacy = await api.SignInNewUserAsync(admin, await CreateCompanyAsync(admin, "Pharmacy"));
        var batch = await CreateBatchAsync(factory, await CreateProductAsync(factory), quantity: 5);

        Assert.Equal(HttpStatusCode.NotFound, await StartAsync(otherFactory, batch));
        Assert.Equal(HttpStatusCode.Forbidden, await StartAsync(admin, batch));
        Assert.Equal(HttpStatusCode.Forbidden, await StartAsync(pharmacy, batch));
        Assert.Equal(HttpStatusCode.OK, await StartAsync(factory, batch));

        Assert.Equal(5, (await BoxesOfAsync(factory, batch)).GetProperty("total").GetInt32());
        Assert.Equal(5, (await BoxesOfAsync(admin, batch)).GetProperty("total").GetInt32());

        // The database wall also works alone: without a login, no box is visible.
        using var scope = api.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>().Boxes.AnyAsync(Token));

        foreach (var stranger in new[] { otherFactory, pharmacy })
        {
            Assert.Equal(HttpStatusCode.NotFound,
                await StatusAsync(stranger.GetAsync($"/api/v1/batches/{batch}/boxes", Token)));
            Assert.Equal(HttpStatusCode.NotFound,
                await StatusAsync(stranger.GetAsync($"/api/v1/batches/{batch}", Token)));
        }
    }

    [Fact]
    public async Task A_box_is_found_by_its_serial_and_has_its_code()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var gtin = NewGtin();
        var product = await CreateProductAsync(factory, gtin);
        var batch = await CreateBatchAsync(factory, product, "B-7", "2080-03-09", quantity: 50);
        await StartAsync(factory, batch);

        var all = await BoxesOfAsync(factory, batch);
        Assert.Equal(20, all.GetProperty("items").GetArrayLength());
        var serial = all.GetProperty("items")[3].GetProperty("serial").GetString()!;

        var found = await BoxesOfAsync(factory, batch, $"?serial={serial.ToLowerInvariant()}");
        Assert.Equal(1, found.GetProperty("total").GetInt32());
        var box = found.GetProperty("items")[0];
        Assert.Equal("SerialReserved", box.GetProperty("status").GetString());
        Assert.Equal($"(01){gtin}(17)800309(10)B-7(21){serial}", box.GetProperty("code").GetString());
    }

    private static Task<HttpStatusCode> StartAsync(HttpClient client, Guid batch) =>
        StatusAsync(client.PostAsync($"/api/v1/batches/{batch}/start", null, Token));

    private static Task<JsonElement> BoxesOfAsync(HttpClient client, Guid batch, string query = "") =>
        client.GetFromJsonAsync<JsonElement>($"/api/v1/batches/{batch}/boxes{query}", Token);

    private async Task<SaveStatus> SaveBoxesAsync(Guid product, Guid batch, params string[] serials)
    {
        using var scope = api.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBoxStore>();
        return await store.SaveWithBoxesAsync(product, batch, serials, Token);
    }

    private static IQueryable<Domain.Serialization.Box> Boxes(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>().Boxes.IgnoreQueryFilters();
}
