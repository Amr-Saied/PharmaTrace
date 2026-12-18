using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using RabbitMQ.Client;
using static PharmaTrace.Api.IntegrationTests.Steps;

namespace PharmaTrace.Api.IntegrationTests;

[Collection(SharedApi.Name)]
public sealed class PackingTests(ApiFixture api) : IAsyncLifetime
{
    private HttpClient _admin = null!;
    private HttpClient _factory = null!;
    private Guid _company;
    private Guid _location;
    private string _prefix = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _admin = await api.SignInAdminAsync();
        (_factory, _company, _location, _prefix) = await NewFactoryAsync();
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _factory.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Good_boxes_go_into_a_carton_and_closing_packs_them()
    {
        var (product, batch) = await NewBatchAsync(boxesPerCarton: 50);
        var boxes = await ProduceAsync(product, batch, good: 3, bad: 1, notChecked: 1);
        var carton = await OpenCartonAsync();

        var sscc = carton.GetProperty("sscc").GetString()!;
        Assert.Matches($"^0{_prefix}\\d+$", sscc);
        Assert.Equal(18, sscc.Length);

        // The scanner sends the GS1 text, a person may type only the serial.
        var first = await ScanAsync(carton, boxes.Good[0].Code);
        Assert.True(first.GetProperty("accepted").GetBoolean());
        Assert.True((await ScanAsync(carton, boxes.Good[1].Serial.ToLowerInvariant())).GetProperty("accepted").GetBoolean());

        await AssertRefusedAsync(carton, boxes.Good[0].Code, "AlreadyInThisCarton");
        await AssertRefusedAsync(carton, boxes.Bad[0].Code, "Bad");
        await AssertRefusedAsync(carton, boxes.NotChecked[0].Code, "NotChecked");
        await AssertRefusedAsync(carton, "(01)09506000134352(21)NOSUCHBOX", "UnknownBox");
        await AssertRefusedAsync(carton, "hello world", "UnreadableCode");

        using var closed = await _factory.PostAsync(CartonUrl(carton) + "/close", null, Token);
        var after = await closed.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal("Closed", after.GetProperty("status").GetString());
        Assert.Equal(2, after.GetProperty("boxCount").GetInt32());

        var statuses = await StatusesAsync(batch);
        Assert.Equal("Packed", statuses[boxes.Good[0].Serial]);
        Assert.Equal("Packed", statuses[boxes.Good[1].Serial]);
        Assert.Equal("Commissioned", statuses[boxes.Good[2].Serial]);

        // A closed carton does not change.
        await AssertRefusedAsync(carton, boxes.Good[2].Code, "CartonNotOpen");
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            _factory.DeleteAsync($"{CartonUrl(carton)}/boxes/{boxes.Good[0].Serial}", Token)));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(_factory.PostAsync(CartonUrl(carton) + "/close", null, Token)));

        // A packed box cannot go into a second carton.
        var second = await OpenCartonAsync();
        var refused = await AssertRefusedAsync(second, boxes.Good[0].Code, "InAnotherCarton");
        Assert.Contains(sscc, refused.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_carton_takes_one_batch_and_only_as_many_boxes_as_the_product_says()
    {
        var (product, batchA) = await NewBatchAsync(boxesPerCarton: 2);
        var batchB = await StartBatchAsync(product, "B-2");
        var a = await ProduceAsync(product, batchA, good: 3);
        var b = await ProduceAsync(product, batchB, good: 1);
        var carton = await OpenCartonAsync();

        // An empty carton cannot close.
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(_factory.PostAsync(CartonUrl(carton) + "/close", null, Token)));

        await ScanAsync(carton, a.Good[0].Code);
        await AssertRefusedAsync(carton, b.Good[0].Code, "OtherBatch");
        var full = await ScanAsync(carton, a.Good[1].Code);
        Assert.Equal("2", $"{full.GetProperty("carton").GetProperty("boxCount")}");
        await AssertRefusedAsync(carton, a.Good[2].Code, "CartonFull");

        // "Remove the last box" makes room again.
        using var removed = await _factory.DeleteAsync($"{CartonUrl(carton)}/boxes/{a.Good[1].Serial}", Token);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.True((await ScanAsync(carton, a.Good[2].Code)).GetProperty("accepted").GetBoolean());
        Assert.Equal("Commissioned", (await StatusesAsync(batchA))[a.Good[1].Serial]);
    }

    [Fact]
    public async Task One_box_scanned_into_two_cartons_at_the_same_moment_goes_into_one()
    {
        var (product, batch) = await NewBatchAsync(boxesPerCarton: 50);
        var boxes = await ProduceAsync(product, batch, good: 10);
        var first = await OpenCartonAsync();
        var second = await OpenCartonAsync();

        foreach (var box in boxes.Good)
        {
            var answers = await Task.WhenAll(ScanAsync(first, box.Code), ScanAsync(second, box.Code));

            Assert.Single(answers, answer => answer.GetProperty("accepted").GetBoolean());
            Assert.Single(answers, answer => answer.GetProperty("refusal").GetString() == "InAnotherCarton");
        }

        var counts = await Task.WhenAll(CountAsync(first), CountAsync(second));
        Assert.Equal(10, counts.Sum());
    }

    [Fact]
    public async Task Trace_events_cannot_change_or_be_deleted()
    {
        var (product, batch) = await NewBatchAsync(boxesPerCarton: 50);
        var boxes = await ProduceAsync(product, batch, good: 2);
        var carton = await OpenCartonAsync();
        await ScanAsync(carton, boxes.Good[0].Code);
        await ScanAsync(carton, boxes.Good[1].Code);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_factory.PostAsync(CartonUrl(carton) + "/close", null, Token)));

        var id = carton.GetProperty("id").GetGuid();
        var items = $"SELECT COUNT(*) FROM TraceEventItems WHERE ParentUnitId = '{id}' AND BoxId IS NOT NULL";
        Assert.Equal(2, await ScalarAsync(items));

        var ofCarton = $"Id IN (SELECT EventId FROM TraceEventItems WHERE ParentUnitId = '{id}')";
        foreach (var change in new[]
        {
            $"UPDATE TraceEvents SET Reason = 'x' WHERE {ofCarton}",
            $"DELETE FROM TraceEvents WHERE {ofCarton}",
            $"DELETE FROM TraceEventItems WHERE ParentUnitId = '{id}'",
        })
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => ScalarAsync(change));
            Assert.Contains("Trace events cannot change", error.Message, StringComparison.Ordinal);
        }

        Assert.Equal(2, await ScalarAsync(items));
    }

    [Fact]
    public async Task A_company_packs_only_its_own_boxes_at_its_own_locations()
    {
        var (product, batch) = await NewBatchAsync(boxesPerCarton: 50);
        var boxes = await ProduceAsync(product, batch, good: 1);
        var carton = await OpenCartonAsync();

        var (other, _, otherLocation, _) = await NewFactoryAsync();
        using (other)
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.GetAsync(CartonUrl(carton), Token)));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(
                other.PostAsJsonAsync(CartonUrl(carton) + "/scans", new { code = boxes.Good[0].Code }, Token)));
            Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
                other.PostAsJsonAsync("/api/v1/cartons", new { locationId = _location }, Token)));

            var own = await CreateAsync(other, "/api/v1/cartons", new { locationId = otherLocation });
            await AssertRefusedAsync(own, boxes.Good[0].Code, "UnknownBox", other);
        }

        // The Admin sees every carton, but does not pack.
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_admin.GetAsync(CartonUrl(carton), Token)));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(
            _admin.PostAsJsonAsync(CartonUrl(carton) + "/scans", new { code = boxes.Good[0].Code }, Token)));

        var list = await _factory.GetFromJsonAsync<JsonElement>(
            $"/api/v1/cartons?status=Open&locationId={_location}", Token);
        Assert.Equal(1, list.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_factory_without_a_gs1_prefix_cannot_open_a_carton()
    {
        var company = await CreateCompanyAsync(_admin, "Factory");
        var location = await CreateLocationAsync(_admin, company);
        using var factory = await api.SignInNewUserAsync(_admin, company);

        using var response = await factory.PostAsJsonAsync("/api/v1/cartons", new { locationId = location }, Token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("GS1 prefix", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Closed_cartons_go_onto_a_pallet_and_closing_saves_one_event()
    {
        var (product, batchA) = await NewBatchAsync(boxesPerCarton: 50);
        var batchB = await StartBatchAsync(product, "B-2");
        var a = await ProduceAsync(product, batchA, good: 3);
        var b = await ProduceAsync(product, batchB, good: 1);
        var first = await CloseCartonAsync(a.Good[0]);
        var second = await CloseCartonAsync(b.Good[0]);
        var pallet = await OpenPalletAsync();
        var other = await OpenPalletAsync();

        var sscc = pallet.GetProperty("sscc").GetString()!;
        Assert.Matches($"^1{_prefix}\\d+$", sscc);
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(_factory.PostAsync(PalletUrl(pallet) + "/close", null, Token)));

        // Two batches on one pallet are allowed.
        Assert.True((await PutAsync(pallet, "(00)" + Code(first))).GetProperty("accepted").GetBoolean());
        Assert.True((await PutAsync(pallet, Code(second))).GetProperty("accepted").GetBoolean());

        await AssertNotPutAsync(pallet, Code(first), "AlreadyOnThisPallet");
        await AssertNotPutAsync(pallet, sscc, "NotACarton");
        await AssertNotPutAsync(pallet, a.Good[1].Code, "UnreadableCode");
        await AssertNotPutAsync(pallet, "095060200000004123", "UnknownCarton");
        await AssertNotPutAsync(pallet, Code(await OpenCartonAsync()), "CartonOpen");
        var refused = await AssertNotPutAsync(other, Code(first), "OnAnotherPallet");
        Assert.Contains(sscc, refused.GetProperty("message").GetString(), StringComparison.Ordinal);

        var elsewhere = await CreateLocationAsync(_admin, _company);
        await AssertNotPutAsync(pallet, Code(await CloseCartonAsync(a.Good[1], elsewhere)), "OtherPlace");

        // A carton comes off an open pallet, and can go on again.
        var remove = $"{PalletUrl(pallet)}/cartons/{first.GetProperty("id").GetGuid()}";
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_factory.DeleteAsync(remove, Token)));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_factory.DeleteAsync(remove, Token)));
        Assert.True((await PutAsync(pallet, Code(first))).GetProperty("accepted").GetBoolean());

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_factory.PostAsync(PalletUrl(pallet) + "/close", null, Token)));

        var id = pallet.GetProperty("id").GetGuid();
        var items = $"FROM TraceEventItems WHERE ParentUnitId = '{id}' AND UnitId IS NOT NULL";
        Assert.Equal(2, await ScalarAsync($"SELECT COUNT(*) {items}"));
        Assert.Equal(1, await ScalarAsync($"SELECT COUNT(DISTINCT EventId) {items}"));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(_factory.DeleteAsync(remove, Token)));
        await AssertNotPutAsync(pallet, Code(first), "PalletNotOpen");

        var list = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/cartons?palletId={id}", Token);
        Assert.Equal(2, list.GetProperty("total").GetInt32());

        // A pallet is not a carton, and the other way round.
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_factory.GetAsync($"/api/v1/cartons/{id}", Token)));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(
            _factory.GetAsync($"/api/v1/pallets/{first.GetProperty("id").GetGuid()}", Token)));
    }

    [Fact]
    public async Task One_carton_scanned_onto_two_pallets_at_the_same_moment_goes_onto_one()
    {
        var (product, batch) = await NewBatchAsync(boxesPerCarton: 50);
        var boxes = await ProduceAsync(product, batch, good: 8);
        var first = await OpenPalletAsync();
        var second = await OpenPalletAsync();

        foreach (var box in boxes.Good)
        {
            var code = Code(await CloseCartonAsync(box));
            var answers = await Task.WhenAll(PutAsync(first, code), PutAsync(second, code));

            Assert.Single(answers, answer => answer.GetProperty("accepted").GetBoolean());
            Assert.Single(answers, answer => answer.GetProperty("refusal").GetString() == "OnAnotherPallet");
        }
    }

    [Fact]
    public async Task A_company_sees_and_fills_only_its_own_pallets()
    {
        var (product, batch) = await NewBatchAsync(boxesPerCarton: 50);
        var boxes = await ProduceAsync(product, batch, good: 1);
        var carton = await CloseCartonAsync(boxes.Good[0]);
        var pallet = await OpenPalletAsync();

        var (other, _, otherLocation, _) = await NewFactoryAsync();
        using (other)
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.GetAsync(PalletUrl(pallet), Token)));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(
                other.PostAsJsonAsync(PalletUrl(pallet) + "/scans", new { code = Code(carton) }, Token)));
            Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
                other.PostAsJsonAsync("/api/v1/pallets", new { locationId = _location }, Token)));

            var own = await CreateAsync(other, "/api/v1/pallets", new { locationId = otherLocation });
            await AssertNotPutAsync(own, Code(carton), "UnknownCarton", other);
        }

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_admin.GetAsync(PalletUrl(pallet), Token)));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(
            _admin.PostAsync(PalletUrl(pallet) + "/close", null, Token)));
    }

    private static string Code(JsonElement unit) => unit.GetProperty("sscc").GetString()!;

    private static string PalletUrl(JsonElement pallet) => $"/api/v1/pallets/{pallet.GetProperty("id").GetGuid()}";

    private Task<JsonElement> OpenPalletAsync() =>
        CreateAsync(_factory, "/api/v1/pallets", new { locationId = _location });

    private Task<JsonElement> PutAsync(JsonElement pallet, string code) =>
        CreateAsync(_factory, PalletUrl(pallet) + "/scans", new { code });

    private async Task<JsonElement> AssertNotPutAsync(
        JsonElement pallet, string code, string refusal, HttpClient? client = null)
    {
        var answer = await CreateAsync(client ?? _factory, PalletUrl(pallet) + "/scans", new { code });
        Assert.False(answer.GetProperty("accepted").GetBoolean());
        Assert.Equal(refusal, answer.GetProperty("refusal").GetString());
        return answer;
    }

    private async Task<JsonElement> CloseCartonAsync(ProducedBox box, Guid? location = null)
    {
        var carton = await CreateAsync(_factory, "/api/v1/cartons", new { locationId = location ?? _location });
        Assert.True((await ScanAsync(carton, box.Code)).GetProperty("accepted").GetBoolean());
        using var closed = await _factory.PostAsync(CartonUrl(carton) + "/close", null, Token);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        return await closed.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    private sealed record ProducedBox(string Serial, string Code);

    private sealed record Produced(ProducedBox[] Good, ProducedBox[] Bad, ProducedBox[] NotChecked);

    private async Task<(HttpClient Client, Guid Company, Guid Location, string Prefix)> NewFactoryAsync()
    {
        var company = await CreateCompanyAsync(_admin, "Factory");
        var prefix = NewGs1Prefix();
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(
            _admin.PutAsJsonAsync($"/api/v1/companies/{company}/gs1-prefix", new { gs1Prefix = prefix }, Token)));
        var location = await CreateLocationAsync(_admin, company);
        return (await api.SignInNewUserAsync(_admin, company), company, location, prefix);
    }

    private async Task<(Guid Product, Guid Batch)> NewBatchAsync(int boxesPerCarton)
    {
        var product = (await CreateAsync(_factory, "/api/v1/products",
            new { gtin = NewGtin(), name = "Demorin", boxesPerCarton })).GetProperty("id").GetGuid();
        return (product, await StartBatchAsync(product, "B-1"));
    }

    private async Task<Guid> StartBatchAsync(Guid product, string number)
    {
        var batch = await CreateBatchAsync(_factory, product, number, quantity: 20);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(
            _factory.PostAsync($"/api/v1/batches/{batch}/start", null, Token)));
        return batch;
    }

    /// <summary>The camera of the line sends its results through RabbitMQ, as in production.</summary>
    private async Task<Produced> ProduceAsync(Guid product, Guid batch, int good, int bad = 0, int notChecked = 0)
    {
        var page = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/batches/{batch}/boxes?pageSize=100", Token);
        var all = page.GetProperty("items").EnumerateArray()
            .Select(box => new ProducedBox(box.GetProperty("serial").GetString()!, box.GetProperty("code").GetString()!))
            .ToArray();
        var produced = new Produced(all[..good], all[good..(good + bad)], all[(good + bad)..(good + bad + notChecked)]);

        var factory = new ConnectionFactory { Uri = new Uri(api.RabbitMqUrl) };
        await using (var rabbit = await factory.CreateConnectionAsync(Token))
        await using (var channel = await rabbit.CreateChannelAsync(cancellationToken: Token))
        {
            foreach (var (box, isGood) in produced.Good.Select(box => (box, true)).Concat(produced.Bad.Select(box => (box, false))))
            {
                var message = JsonSerializer.Serialize(
                    new { productId = product, serial = box.Serial, isGood, checkedAt = DateTimeOffset.UtcNow });
                await channel.BasicPublishAsync("", "line.box-results", Encoding.UTF8.GetBytes(message), Token);
            }
        }

        for (var attempt = 0; attempt < 150; attempt++)
        {
            var now = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/batches/{batch}/progress", Token);
            if (now.GetProperty("good").GetInt32() == good && now.GetProperty("bad").GetInt32() == bad)
            {
                return produced;
            }

            await Task.Delay(200, Token);
        }

        throw new TimeoutException("The line results did not arrive.");
    }

    private async Task<JsonElement> OpenCartonAsync() =>
        await CreateAsync(_factory, "/api/v1/cartons", new { locationId = _location });

    private static string CartonUrl(JsonElement carton) => $"/api/v1/cartons/{carton.GetProperty("id").GetGuid()}";

    private Task<JsonElement> ScanAsync(JsonElement carton, string code) =>
        CreateAsync(_factory, CartonUrl(carton) + "/scans", new { code });

    private async Task<JsonElement> AssertRefusedAsync(
        JsonElement carton, string code, string refusal, HttpClient? client = null)
    {
        var answer = await CreateAsync(client ?? _factory, CartonUrl(carton) + "/scans", new { code });
        Assert.False(answer.GetProperty("accepted").GetBoolean());
        Assert.Equal(refusal, answer.GetProperty("refusal").GetString());
        return answer;
    }

    private async Task<int> CountAsync(JsonElement carton) =>
        (await _factory.GetFromJsonAsync<JsonElement>(CartonUrl(carton), Token)).GetProperty("boxCount").GetInt32();

    private async Task<Dictionary<string, string>> StatusesAsync(Guid batch)
    {
        var page = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/batches/{batch}/boxes?pageSize=100", Token);
        return page.GetProperty("items").EnumerateArray().ToDictionary(
            box => box.GetProperty("serial").GetString()!, box => box.GetProperty("status").GetString()!);
    }

    private async Task<int> ScalarAsync(string command)
    {
        var database = new SqlConnectionStringBuilder(api.SqlServerUrl) { InitialCatalog = "PharmaTrace" };
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(Token);
        await using var sql = new SqlCommand(command, connection);
        return Convert.ToInt32(await sql.ExecuteScalarAsync(Token) ?? 0, null);
    }
}
