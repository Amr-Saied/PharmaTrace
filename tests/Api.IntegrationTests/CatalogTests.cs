using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaTrace.Domain.Packing;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Infrastructure.Demo;
using PharmaTrace.Infrastructure.Persistence;
using static PharmaTrace.Api.IntegrationTests.Steps;

namespace PharmaTrace.Api.IntegrationTests;

[Collection(SharedApi.Name)]
public sealed class CatalogTests(ApiFixture api)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Factory_A_gets_nothing_from_factory_B()
    {
        using var admin = await api.SignInAdminAsync();
        using var factoryA = await api.SignInFactoryAsync(admin);
        using var factoryB = await api.SignInFactoryAsync(admin);
        var productA = await CreateProductAsync(factoryA);
        var productB = await CreateProductAsync(factoryB);
        var batchA = await CreateBatchAsync(factoryA, productA);
        var batchB = await CreateBatchAsync(factoryB, productB);

        Assert.Equal([productA], await IdsAsync(factoryA, "/api/v1/products"));
        Assert.Equal([batchA], await IdsAsync(factoryA, "/api/v1/batches"));
        Assert.Empty(await IdsAsync(factoryA, $"/api/v1/batches?productId={productB}"));

        Task<HttpResponseMessage>[] requests =
        [
            factoryA.GetAsync($"/api/v1/products/{productB}", Token),
            factoryA.PutAsJsonAsync($"/api/v1/products/{productB}", new { gtin = NewGtin(), name = "Mine", boxesPerCarton = 50 }, Token),
            factoryA.PostAsJsonAsync("/api/v1/batches", NewBatch(productB), Token),
            factoryA.PutAsJsonAsync($"/api/v1/batches/{batchB}", NewBatch(productB), Token),
            factoryA.PostAsync($"/api/v1/batches/{batchB}/cancel", null, Token),
        ];
        foreach (var request in requests)
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(request));
        }
    }

    [Fact]
    public async Task The_admin_sees_products_with_the_factory_name_but_cannot_change_them()
    {
        using var admin = await api.SignInAdminAsync();
        var name = NewName();
        var company = await Steps.CreateCompanyAsync(admin, "Factory", name);
        using var factory = await api.SignInNewUserAsync(admin, company);
        var product = await CreateProductAsync(factory);
        var batch = await CreateBatchAsync(factory, product);

        var seen = await admin.GetFromJsonAsync<JsonElement>($"/api/v1/products/{product}", Token);
        Assert.Equal(name, seen.GetProperty("manufacturerName").GetString());

        using var pharmacy = await api.SignInNewUserAsync(admin, await Steps.CreateCompanyAsync(admin, "Pharmacy"));
        foreach (var client in new[] { admin, pharmacy })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(
                client.PostAsJsonAsync("/api/v1/products", new { gtin = NewGtin(), name = "X", boxesPerCarton = 50 }, Token)));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(
                client.PostAsync($"/api/v1/batches/{batch}/cancel", null, Token)));
        }
    }

    [Fact]
    public async Task The_admin_can_list_the_products_of_one_factory()
    {
        using var admin = await api.SignInAdminAsync();
        var companyA = await Steps.CreateCompanyAsync(admin, "Factory");
        var companyB = await Steps.CreateCompanyAsync(admin, "Factory");
        using var factoryA = await api.SignInNewUserAsync(admin, companyA);
        using var factoryB = await api.SignInNewUserAsync(admin, companyB);
        var productA = await CreateProductAsync(factoryA);
        var productB = await CreateProductAsync(factoryB);

        Assert.Equal([productA], await IdsAsync(admin, $"/api/v1/products?manufacturerId={companyA}"));
        Assert.Equal([productB], await IdsAsync(admin, $"/api/v1/products?manufacturerId={companyB}"));

        // A factory cannot use the filter to look at another factory.
        Assert.Empty(await IdsAsync(factoryA, $"/api/v1/products?manufacturerId={companyB}"));
    }

    [Fact]
    public async Task A_gtin_is_unique_for_all_factories_also_without_the_first_zero()
    {
        using var admin = await api.SignInAdminAsync();
        using var factoryA = await api.SignInFactoryAsync(admin);
        using var factoryB = await api.SignInFactoryAsync(admin);
        var gtin = NewGtin();

        var statuses = await Task.WhenAll(
            StatusAsync(factoryA.PostAsJsonAsync("/api/v1/products", new { gtin, name = "One", boxesPerCarton = 50 }, Token)),
            StatusAsync(factoryB.PostAsJsonAsync("/api/v1/products", new { gtin = gtin[1..], name = "Two", boxesPerCarton = 50 }, Token)));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statuses.Order());
    }

    [Fact]
    public async Task The_gtin_can_change_only_before_the_first_batch()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var product = await CreateProductAsync(factory);
        var url = $"/api/v1/products/{product}";
        var gtin = NewGtin();
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(
            factory.PutAsJsonAsync(url, new { gtin, name = "Fixed", boxesPerCarton = 24 }, Token)));

        await CreateBatchAsync(factory, product);

        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            factory.PutAsJsonAsync(url, new { gtin = NewGtin(), name = "Again", boxesPerCarton = 24 }, Token)));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(
            factory.PutAsJsonAsync(url, new { gtin, name = "Only the name", boxesPerCarton = 24 }, Token)));
    }

    [Fact]
    public async Task A_gtin_change_and_the_first_batch_cannot_both_win()
    {
        using var admin = await api.SignInAdminAsync();
        var company = await Steps.CreateCompanyAsync(admin, "Factory");
        using var factory = await api.SignInNewUserAsync(admin, company);
        var id = await CreateProductAsync(factory);

        // Both requests read the product before one of them saves.
        using var first = api.Services.CreateScope();
        using var second = api.Services.CreateScope();
        var firstDb = first.ServiceProvider.GetRequiredService<PharmaTraceDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<PharmaTraceDbContext>();
        var changed = await firstDb.Products.IgnoreQueryFilters().SingleAsync(product => product.Id == id, Token);
        var withBatch = await secondDb.Products.IgnoreQueryFilters().SingleAsync(product => product.Id == id, Token);

        changed.Change(NewGtin(), "New GTIN", 50);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        secondDb.Batches.Add(withBatch.AddBatch(Guid.NewGuid(), new("B-1", today.AddYears(1), 10), today));

        await secondDb.SaveChangesAsync(Token);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => firstDb.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task A_cancelled_batch_stays_in_the_list_and_keeps_its_number()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var product = await CreateProductAsync(factory);
        var batch = await CreateBatchAsync(factory, product, "B-1");
        var url = $"/api/v1/batches/{batch}";

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(
            factory.PutAsJsonAsync(url, NewBatch(product, "B-2"), Token)));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(factory.PostAsync($"{url}/cancel", null, Token)));

        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(factory.PostAsync($"{url}/cancel", null, Token)));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            factory.PutAsJsonAsync(url, NewBatch(product, "B-3"), Token)));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            factory.PostAsJsonAsync("/api/v1/batches", NewBatch(product, "B-2"), Token)));

        Assert.Equal([batch], await IdsAsync(factory, "/api/v1/batches?status=Cancelled"));
        Assert.Empty(await IdsAsync(factory, "/api/v1/batches?status=Planned"));
    }

    [Fact]
    public async Task Two_products_can_use_the_same_batch_number()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);

        await CreateBatchAsync(factory, await CreateProductAsync(factory), "SAME");
        await CreateBatchAsync(factory, await CreateProductAsync(factory), "SAME");
    }

    [Fact]
    public async Task Wrong_products_and_batches_are_refused()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var productId = await CreateProductAsync(factory);
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd", null);

        (string Url, object Body)[] requests =
        [
            ("/api/v1/products", new { gtin = "09506000134353", name = "Wrong last digit", boxesPerCarton = 50 }),
            ("/api/v1/products", new { gtin = NewGtin(), name = " ", boxesPerCarton = 50 }),
            ("/api/v1/products", new { gtin = NewGtin(), name = "No boxes", boxesPerCarton = 0 }),
            ("/api/v1/products", new { gtin = NewGtin(), name = "Too many", boxesPerCarton = 1_001 }),
            ("/api/v1/batches", new { productId, batchNumber = "B 1", expiryDate = NextYear, plannedQuantity = 10 }),
            ("/api/v1/batches", new { productId, batchNumber = "B1", expiryDate = today, plannedQuantity = 10 }),
            ("/api/v1/batches", new { productId, batchNumber = "B1", expiryDate = NextYear, plannedQuantity = 0 }),
            ("/api/v1/batches", new { productId, batchNumber = "B1", expiryDate = NextYear, plannedQuantity = 100_001 }),
        ];
        foreach (var (url, body) in requests)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(factory.PostAsJsonAsync(url, body, Token)));
        }
    }

    [Fact]
    public async Task Batches_are_sorted_and_products_are_found_by_name_or_gtin()
    {
        using var admin = await api.SignInAdminAsync();
        using var factory = await api.SignInFactoryAsync(admin);
        var gtin = NewGtin();
        var product = await CreateProductAsync(factory, gtin, "Demorin");
        await CreateProductAsync(factory, name: "Other");
        var late = await CreateBatchAsync(factory, product, "A", "2090-01-01");
        var early = await CreateBatchAsync(factory, product, "B", "2080-01-01");

        Assert.Equal([early, late], await IdsAsync(factory, "/api/v1/batches"));
        Assert.Equal([late, early], await IdsAsync(factory, "/api/v1/batches?sort=ExpiryLast"));
        Assert.Equal([late, early], await IdsAsync(factory, "/api/v1/batches?sort=BatchNumber"));
        Assert.Equal([product], await IdsAsync(factory, "/api/v1/products?search=demo"));
        Assert.Equal([product], await IdsAsync(factory, $"/api/v1/products?search={gtin[1..]}"));
    }

    [Fact]
    public async Task Demo_data_is_added_only_once_and_its_users_can_sign_in()
    {
        using var scope = api.Services.CreateScope();
        var first = await DemoData.AddAsync(scope.ServiceProvider, Token);
        var second = await DemoData.AddAsync(scope.ServiceProvider, Token);

        Assert.True(first.AddedRows > 50);
        Assert.Equal(0, second.AddedRows);
        foreach (var email in first.Users)
        {
            using var client = api.CreateHttpsClient();
            using var login = await LoginAsync(client, email, ApiFixture.AdminPassword);
            UseToken(client, await login.Content.ReadFromJsonAsync<JsonElement>(Token));
            Assert.NotEmpty(await IdsAsync(client, "/api/v1/locations"));
        }

        // Cartons and pallets in every state, as if people had packed them.
        using var nile = api.CreateHttpsClient();
        using var session = await LoginAsync(nile, "user@nile-pharma.test", ApiFixture.AdminPassword);
        UseToken(nile, await session.Content.ReadFromJsonAsync<JsonElement>(Token));
        // The warehouse pallet with 4 cartons is on its way, so they are not in this list.
        Assert.Equal(13, (await IdsAsync(nile, "/api/v1/cartons?status=Closed&pageSize=100")).Count);
        Assert.Equal(4, (await IdsAsync(nile, "/api/v1/cartons?status=Open&pageSize=100")).Count);
        Assert.Equal(2, (await IdsAsync(nile, "/api/v1/pallets?status=Open")).Count);

        foreach (var (status, count) in new[]
            { ("Draft", 1), ("InTransit", 2), ("Cancelled", 1), ("Received", 1), ("ReceivedWithDifferences", 1) })
        {
            Assert.Equal(count, (await IdsAsync(nile, $"/api/v1/shipments?status={status}")).Count);
        }

        Assert.Single(await IdsAsync(nile, "/api/v1/pallets?status=Closed"));
        var pallets = await IdsAsync(nile, "/api/v1/pallets");
        Assert.Equal(5, pallets.Count);
        foreach (var pallet in pallets)
        {
            var saved = await nile.GetFromJsonAsync<JsonElement>($"/api/v1/pallets/{pallet}", Token);
            var cartons = await IdsAsync(nile, $"/api/v1/cartons?palletId={pallet}&pageSize=100");
            Assert.Equal(saved.GetProperty("cartonCount").GetInt32(), cartons.Count);
        }

        // One event for each closed carton and pallet and each sent or received shipment. A carton that is not
        // open has only packed boxes.
        var db = scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>();
        Assert.Equal((20 + 9) + (3 + 2) + (2 + 4) + 2, await db.TraceEvents.IgnoreQueryFilters().CountAsync(trace => trace.Reason == "Demo data", Token));
        Assert.Equal(0, await db.LogisticUnits.IgnoreQueryFilters().CountAsync(unit =>
            unit.Type == UnitType.Carton
            && unit.BoxCount != db.Boxes.IgnoreQueryFilters().Count(box => box.CartonId == unit.Id
                && (box.Status == BoxStatus.Packed) == (unit.Status != UnitStatus.Open)), Token));
    }
}
