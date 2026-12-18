using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using static PharmaTrace.Api.IntegrationTests.Steps;

namespace PharmaTrace.Api.IntegrationTests;

[Collection(SharedApi.Name)]
public sealed class ShipmentTests(ApiFixture api) : IAsyncLifetime
{
    private const string Url = "/api/v1/shipments";

    private HttpClient _admin = null!;
    private HttpClient _factory = null!;
    private Guid _company;
    private Guid _from;
    private Guid _to;
    private string _distributor = null!;
    private Guid _distributorId;
    private Queue<string> _serials = null!;
    private Guid _batch;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _admin = await api.SignInAdminAsync();
        _company = await CreateCompanyAsync(_admin, "Factory");
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_admin.PutAsJsonAsync(
            $"/api/v1/companies/{_company}/gs1-prefix", new { gs1Prefix = NewGs1Prefix() }, Token)));
        _from = await CreateLocationAsync(_admin, _company);
        _factory = await api.SignInNewUserAsync(_admin, _company);

        _distributor = NewName();
        _distributorId = await CreateCompanyAsync(_admin, "Distributor", _distributor);
        _to = await CreateLocationAsync(_admin, _distributorId);

        // 20 good boxes. The line itself has its own tests, so here the result comes from SQL.
        _batch = await CreateBatchAsync(_factory, await CreateProductAsync(_factory), quantity: 20);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_factory.PostAsync($"/api/v1/batches/{_batch}/start", null, Token)));
        await SqlAsync($"UPDATE Boxes SET Status = 'Commissioned', CheckedAt = SYSDATETIMEOFFSET() WHERE BatchId = '{_batch}'");
        var boxes = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/batches/{_batch}/boxes?pageSize=100", Token);
        _serials = new(boxes.GetProperty("items").EnumerateArray().Select(box => box.GetProperty("serial").GetString()!));
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _factory.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_pallet_and_a_loose_carton_travel_together()
    {
        var onPallet = await CartonAsync();
        var pallet = await PalletAsync(onPallet, await CartonAsync());
        var loose = await CartonAsync();
        var shipment = await CreateShipmentAsync();
        Assert.Matches(@"^SH-\d+$", shipment.GetProperty("number").GetString());
        Assert.Equal(_distributor, shipment.GetProperty("to").GetProperty("companyName").GetString());
        Assert.Equal(HttpStatusCode.Conflict, await PostAsync(shipment, "ship"));

        Assert.True((await ScanAsync(shipment, Code(pallet))).GetProperty("accepted").GetBoolean());
        var second = await ScanAsync(shipment, "(00)" + Code(loose));
        Assert.True(second.GetProperty("accepted").GetBoolean());
        Assert.Equal((1, 1), Counts(second.GetProperty("shipment")));

        await AssertRefusedAsync(shipment, Code(pallet), "AlreadyInThisShipment");
        await AssertRefusedAsync(shipment, Code(onPallet), "OnPallet");
        await AssertRefusedAsync(shipment, "hello", "UnreadableCode");

        var units = (await _factory.GetFromJsonAsync<JsonElement>($"{Address(shipment)}/units", Token))
            .GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal([Id(loose), Id(pallet)], units.Select(Id));
        Assert.Equal(2, units[1].GetProperty("boxCount").GetInt32());

        Assert.Equal(HttpStatusCode.OK, await PostAsync(shipment, "ship"));
        Assert.Equal("InTransit", (await GetAsync(shipment)).GetProperty("status").GetString());

        // One row changes for a pallet: its cartons follow it, and the trace event names only the pallet.
        Assert.Equal("InTransit", await StatusOfAsync(pallet));
        Assert.Equal("InTransit", await StatusOfAsync(loose));
        Assert.Equal("Closed", await StatusOfAsync(onPallet));
        Assert.Equal(2, await SqlAsync(
            "SELECT COUNT(*) FROM TraceEventItems item JOIN TraceEvents trace ON trace.Id = item.EventId " +
            $"WHERE trace.Type = 'Shipping' AND trace.LocationId = '{_from}'"));

        // They are not at the factory any more, so the packing lists do not show them.
        Assert.Empty(await IdsAsync(_factory, $"/api/v1/cartons?status=Closed&locationId={_from}"));
        Assert.Empty(await IdsAsync(_factory, $"/api/v1/pallets?status=Closed&locationId={_from}"));

        // After it left, nothing changes.
        Assert.Equal(HttpStatusCode.Conflict, await PostAsync(shipment, "ship"));
        Assert.Equal(HttpStatusCode.Conflict, await PostAsync(shipment, "cancel"));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            _factory.DeleteAsync($"{Address(shipment)}/units/{Id(loose)}", Token)));
        await AssertRefusedAsync(shipment, Code(loose), "ShipmentNotDraft");
        await AssertRefusedAsync(await CreateShipmentAsync(), Code(loose), "InTransit");
    }

    [Fact]
    public async Task Units_that_cannot_travel_are_refused()
    {
        var shipment = await CreateShipmentAsync();
        await AssertRefusedAsync(shipment, Code(await CartonAsync(close: false)), "UnitOpen");
        await AssertRefusedAsync(shipment, "095060200000000019", "UnknownUnit");

        var elsewhere = await CreateLocationAsync(_admin, _company);
        await AssertRefusedAsync(shipment, Code(await CartonAsync(location: elsewhere)), "OtherPlace");

        var taken = await CartonAsync();
        var other = await CreateShipmentAsync();
        Assert.True((await ScanAsync(other, Code(taken))).GetProperty("accepted").GetBoolean());
        var refused = await AssertRefusedAsync(shipment, Code(taken), "InAnotherShipment");
        Assert.Contains(other.GetProperty("number").GetString()!, refused.GetProperty("message").GetString());

        // A carton that waits for its truck cannot go on a pallet.
        var pallet = await CreateAsync(_factory, "/api/v1/pallets", new { locationId = _from });
        var put = await CreateAsync(_factory, $"/api/v1/pallets/{Id(pallet)}/scans", new { code = Code(taken) });
        Assert.Equal("InShipment", put.GetProperty("refusal").GetString());
    }

    [Fact]
    public async Task An_expired_batch_is_refused_at_the_scan_and_also_at_the_moment_of_sending()
    {
        var pallet = await PalletAsync(await CartonAsync());
        var shipment = await CreateShipmentAsync();
        Assert.True((await ScanAsync(shipment, Code(pallet))).GetProperty("accepted").GetBoolean());

        await SqlAsync($"UPDATE Batches SET ExpiryDate = CAST(SYSUTCDATETIME() AS date) WHERE Id = '{_batch}'");

        Assert.Equal(HttpStatusCode.Conflict, await PostAsync(shipment, "ship"));
        Assert.Equal("Closed", await StatusOfAsync(pallet));
        await AssertRefusedAsync(shipment, Code(await CartonAsync()), "Expired");
    }

    [Fact]
    public async Task Removing_and_cancelling_give_the_units_free()
    {
        var (first, second) = (await CartonAsync(), await CartonAsync());
        var shipment = await CreateShipmentAsync();
        await ScanAsync(shipment, Code(first));
        await ScanAsync(shipment, Code(second));

        var remove = $"{Address(shipment)}/units/{Id(first)}";
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_factory.DeleteAsync(remove, Token)));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_factory.DeleteAsync(remove, Token)));
        Assert.Equal((0, 1), Counts(await GetAsync(shipment)));

        Assert.Equal(HttpStatusCode.OK, await PostAsync(shipment, "cancel"));
        Assert.Equal(HttpStatusCode.Conflict, await PostAsync(shipment, "ship"));

        var next = await CreateShipmentAsync();
        Assert.True((await ScanAsync(next, Code(first))).GetProperty("accepted").GetBoolean());
        Assert.True((await ScanAsync(next, Code(second))).GetProperty("accepted").GetBoolean());
    }

    [Fact]
    public async Task One_carton_scanned_onto_two_shipments_at_the_same_moment_goes_onto_one()
    {
        var (first, second) = (await CreateShipmentAsync(), await CreateShipmentAsync());
        for (var round = 0; round < 8; round++)
        {
            var code = Code(await CartonAsync());
            var answers = await Task.WhenAll(ScanAsync(first, code), ScanAsync(second, code));

            Assert.Single(answers, answer => answer.GetProperty("accepted").GetBoolean());
            Assert.Single(answers, answer => answer.GetProperty("refusal").GetString() == "InAnotherShipment");
        }
    }

    [Fact]
    public async Task A_scan_at_the_moment_of_sending_is_on_the_truck_or_refused()
    {
        for (var round = 0; round < 6; round++)
        {
            var shipment = await CreateShipmentAsync();
            await ScanAsync(shipment, Code(await CartonAsync()));
            var late = await CartonAsync();

            var sending = PostAsync(shipment, "ship");
            var scan = await ScanAsync(shipment, Code(late));
            if (await sending is HttpStatusCode.Conflict)
            {
                Assert.Equal(HttpStatusCode.OK, await PostAsync(shipment, "ship"));
            }

            // Never in between: accepted but left behind, or on the truck without being accepted.
            var accepted = scan.GetProperty("accepted").GetBoolean();
            Assert.Equal((0, accepted ? 2 : 1), Counts(await GetAsync(shipment)));
            Assert.Equal(accepted ? "InTransit" : "Closed", await StatusOfAsync(late));
        }
    }

    [Fact]
    public async Task A_company_sends_to_the_next_step_and_between_its_own_places()
    {
        var own = await CreateLocationAsync(_admin, _company);
        var pharmacy = await CreateLocationAsync(_admin, await CreateCompanyAsync(_admin, "Pharmacy"));
        var otherFactory = await CreateLocationAsync(_admin, await CreateCompanyAsync(_admin, "Factory"));

        Assert.Equal([_to], await DestinationsAsync(_factory, _distributor));
        var all = await DestinationsAsync(_factory, "");
        Assert.DoesNotContain(pharmacy, all);
        Assert.DoesNotContain(otherFactory, all);

        Assert.Equal(HttpStatusCode.OK, await TrySendAsync(_factory, _from, own));
        Assert.Equal(HttpStatusCode.BadRequest, await TrySendAsync(_factory, _from, _from));
        Assert.Equal(HttpStatusCode.Conflict, await TrySendAsync(_factory, _from, pharmacy));
        Assert.Equal(HttpStatusCode.Conflict, await TrySendAsync(_factory, _from, otherFactory));
        Assert.Equal(HttpStatusCode.Conflict, await TrySendAsync(_factory, _to, _from));

        using var distributor = await api.SignInNewUserAsync(_admin, _distributorId);
        Assert.Equal(HttpStatusCode.OK, await TrySendAsync(distributor, _to, pharmacy));
        Assert.Equal(HttpStatusCode.Conflict, await TrySendAsync(distributor, _to, _from));

        // A company that stopped is no destination any more.
        await SetActiveAsync(_admin, $"/api/v1/companies/{_distributorId}/active", false);
        Assert.Empty(await DestinationsAsync(_factory, _distributor));
        Assert.Equal(HttpStatusCode.Conflict, await TrySendAsync(_factory, _from, _to));
    }

    [Fact]
    public async Task Another_company_cannot_see_or_change_a_shipment_and_the_Admin_only_reads()
    {
        var shipment = await CreateShipmentAsync();
        using (var other = await api.SignInFactoryAsync(_admin))
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.GetAsync(Address(shipment), Token)));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.GetAsync(Address(shipment) + "/units", Token)));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(
                other.PostAsJsonAsync(Address(shipment) + "/scans", new { code = "x" }, Token)));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.PostAsync(Address(shipment) + "/cancel", null, Token)));
            Assert.Empty(await IdsAsync(other, Url));
        }

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_admin.GetAsync(Address(shipment), Token)));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_admin.PostAsync(Address(shipment) + "/cancel", null, Token)));
        Assert.Equal([Id(shipment)], await IdsAsync(_factory, $"{Url}?status=Draft"));
        Assert.Empty(await IdsAsync(_factory, $"{Url}?status=InTransit"));
    }

    private static Guid Id(JsonElement item) => item.GetProperty("id").GetGuid();

    private static string Code(JsonElement unit) => unit.GetProperty("sscc").GetString()!;

    private static string Address(JsonElement shipment) => $"{Url}/{Id(shipment)}";

    private static (int Pallets, int Cartons) Counts(JsonElement shipment) =>
        (shipment.GetProperty("palletCount").GetInt32(), shipment.GetProperty("cartonCount").GetInt32());

    private Task<JsonElement> CreateShipmentAsync() =>
        CreateAsync(_factory, Url, new { fromLocationId = _from, toLocationId = _to });

    private static Task<HttpStatusCode> TrySendAsync(HttpClient client, Guid from, Guid to) =>
        StatusAsync(client.PostAsJsonAsync(Url, new { fromLocationId = from, toLocationId = to }, Token));

    private static async Task<IReadOnlyList<Guid>> DestinationsAsync(HttpClient client, string search)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(
            $"{Url}/destinations?pageSize=100&search={Uri.EscapeDataString(search)}", Token);
        return [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("locationId").GetGuid())];
    }

    private Task<JsonElement> GetAsync(JsonElement shipment) =>
        _factory.GetFromJsonAsync<JsonElement>(Address(shipment), Token);

    private Task<HttpStatusCode> PostAsync(JsonElement shipment, string action) =>
        StatusAsync(_factory.PostAsync($"{Address(shipment)}/{action}", null, Token));

    private Task<JsonElement> ScanAsync(JsonElement shipment, string code) =>
        CreateAsync(_factory, Address(shipment) + "/scans", new { code });

    private async Task<JsonElement> AssertRefusedAsync(JsonElement shipment, string code, string refusal)
    {
        var answer = await ScanAsync(shipment, code);
        Assert.False(answer.GetProperty("accepted").GetBoolean());
        Assert.Equal(refusal, answer.GetProperty("refusal").GetString());
        return answer;
    }

    private async Task<string> StatusOfAsync(JsonElement unit)
    {
        var kind = Code(unit)[0] == '1' ? "pallets" : "cartons";
        var saved = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/{kind}/{Id(unit)}", Token);
        return saved.GetProperty("status").GetString()!;
    }

    /// <summary>A carton with one good box.</summary>
    private async Task<JsonElement> CartonAsync(bool close = true, Guid? location = null)
    {
        var carton = await CreateAsync(_factory, "/api/v1/cartons", new { locationId = location ?? _from });
        var scan = await CreateAsync(_factory, $"/api/v1/cartons/{Id(carton)}/scans", new { code = _serials.Dequeue() });
        Assert.True(scan.GetProperty("accepted").GetBoolean());
        return close ? await CloseAsync("cartons", carton) : carton;
    }

    private async Task<JsonElement> PalletAsync(params JsonElement[] cartons)
    {
        var pallet = await CreateAsync(_factory, "/api/v1/pallets", new { locationId = _from });
        foreach (var carton in cartons)
        {
            var put = await CreateAsync(_factory, $"/api/v1/pallets/{Id(pallet)}/scans", new { code = Code(carton) });
            Assert.True(put.GetProperty("accepted").GetBoolean());
        }

        return await CloseAsync("pallets", pallet);
    }

    private async Task<JsonElement> CloseAsync(string kind, JsonElement unit)
    {
        using var closed = await _factory.PostAsync($"/api/v1/{kind}/{Id(unit)}/close", null, Token);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        return await closed.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    private async Task<int> SqlAsync(string command)
    {
        var database = new SqlConnectionStringBuilder(api.SqlServerUrl) { InitialCatalog = "PharmaTrace" };
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(Token);
        await using var sql = new SqlCommand(command, connection);
        return Convert.ToInt32(await sql.ExecuteScalarAsync(Token), null);
    }
}
