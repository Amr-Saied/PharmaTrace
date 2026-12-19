using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using RabbitMQ.Client;
using static PharmaTrace.Api.IntegrationTests.Steps;

namespace PharmaTrace.Api.IntegrationTests;

[Collection(SharedApi.Name)]
public sealed class ReceivingTests(ApiFixture api) : IAsyncLifetime
{
    private const string Url = "/api/v1/shipments";
    private const string NewsQueue = "logistics.shipment-news";

    private HttpClient _admin = null!;
    private HttpClient _factory = null!;
    private HttpClient _distributor = null!;
    private Guid _factoryId;
    private Guid _distributorId;
    private Guid _from;
    private Guid _to;
    private Guid _batch;
    private Queue<string> _serials = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _admin = await api.SignInAdminAsync();
        _factoryId = await CreateCompanyAsync(_admin, "Factory");
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_admin.PutAsJsonAsync(
            $"/api/v1/companies/{_factoryId}/gs1-prefix", new { gs1Prefix = NewGs1Prefix() }, Token)));
        _from = await CreateLocationAsync(_admin, _factoryId);
        _factory = await api.SignInNewUserAsync(_admin, _factoryId);

        _distributorId = await CreateCompanyAsync(_admin, "Distributor");
        _to = await CreateLocationAsync(_admin, _distributorId);
        _distributor = await api.SignInNewUserAsync(_admin, _distributorId);

        _batch = await CreateBatchAsync(_factory, await CreateProductAsync(_factory), quantity: 40);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_factory.PostAsync($"/api/v1/batches/{_batch}/start", null, Token)));
        await SqlAsync($"UPDATE Boxes SET Status = 'Commissioned', CheckedAt = SYSDATETIMEOFFSET() WHERE BatchId = '{_batch}'");
        var boxes = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/batches/{_batch}/boxes?pageSize=100", Token);
        _serials = new(boxes.GetProperty("items").EnumerateArray().Select(box => box.GetProperty("serial").GetString()!));
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _factory.Dispose();
        _distributor.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Everything_arrives_and_then_belongs_to_the_distributor()
    {
        var onPallet = await CartonAsync();
        var pallet = await PalletAsync(onPallet);
        var loose = await CartonAsync();
        var shipment = await SendAsync(pallet, loose);

        Assert.Equal([shipment], await IdsAsync(_distributor, $"{Url}?direction=Incoming"));
        Assert.Empty(await IdsAsync(_distributor, $"{Url}?direction=Outgoing"));
        Assert.Empty(await IdsAsync(_factory, $"{Url}?direction=Incoming"));
        Assert.Equal(HttpStatusCode.Conflict, await ReceiveAsync(shipment));

        // The worker sees what must come, also the units of another company.
        Assert.Equal(2, (await UnitsAsync(_distributor, shipment)).Count);

        await AssertRefusedAsync(shipment, "hello", "UnreadableCode");
        await AssertRefusedAsync(shipment, Code(onPallet), "OnPallet");
        Assert.True(Accepted(await ArriveAsync(shipment, Code(pallet))));
        await AssertRefusedAsync(shipment, Code(pallet), "AlreadyArrived");
        Assert.True(Accepted(await ArriveAsync(shipment, Code(loose))));

        Assert.Equal(HttpStatusCode.OK, await ReceiveAsync(shipment));
        Assert.Equal("Received", (await GetAsync(_distributor, shipment)).GetProperty("status").GetString());
        await AssertRefusedAsync(shipment, Code(loose), "NothingExpected");
        Assert.Equal(0, await ExtrasAsync(shipment));

        // One row changed for the pallet. Its carton still has the old company and follows the pallet.
        Assert.Equal(2, await SqlAsync(
            $"SELECT COUNT(*) FROM LogisticUnits WHERE CompanyId = '{_distributorId}' AND LocationId = '{_to}' AND Status = 'Received' AND ShipmentId IS NULL"));
        Assert.Equal(2, await SqlAsync(
            "SELECT COUNT(*) FROM TraceEventItems item JOIN TraceEvents trace ON trace.Id = item.EventId " +
            $"WHERE trace.Type = 'Receiving' AND trace.LocationId = '{_to}'"));

        // The factory keeps the history of the shipment, but not the goods.
        Assert.Equal(2, (await UnitsAsync(_factory, shipment)).Count);
        Assert.Empty(await IdsAsync(_factory, $"/api/v1/cartons?locationId={_from}"));
        Assert.Empty(await IdsAsync(_factory, "/api/v1/pallets"));
    }

    [Fact]
    public async Task A_missing_carton_is_reported_and_can_arrive_late()
    {
        var (here, missing) = (await CartonAsync(), await CartonAsync());
        var stranger = await CartonAsync();
        var shipment = await SendAsync(here, missing);

        await ArriveAsync(shipment, Code(here));
        var refused = await AssertRefusedAsync(shipment, Code(stranger), "NotInShipment");
        await AssertRefusedAsync(shipment, Code(stranger), "NotInShipment");
        Assert.DoesNotContain("factory", refused.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await ExtrasAsync(shipment));

        Assert.Equal(HttpStatusCode.OK, await ReceiveAsync(shipment));
        var finished = await GetAsync(_distributor, shipment);
        Assert.Equal("ReceivedWithDifferences", finished.GetProperty("status").GetString());
        Assert.Equal(1, finished.GetProperty("arrivedCartonCount").GetInt32());
        Assert.Equal("InTransit", await UnitStatusAsync(missing));
        Assert.Equal("Closed", await UnitStatusAsync(stranger));

        var late = await ArriveAsync(shipment, Code(missing));
        Assert.True(Accepted(late));
        Assert.True(late.GetProperty("isLate").GetBoolean());
        Assert.Equal("Received", await UnitStatusAsync(missing));

        // The history stays true: it was received with differences, and one unit has its own late time.
        Assert.Equal("ReceivedWithDifferences", (await GetAsync(_factory, shipment)).GetProperty("status").GetString());
        Assert.Single(await UnitsAsync(_factory, shipment), unit => unit.GetProperty("isLate").GetBoolean());
        Assert.Equal(2, await SqlAsync(
            $"SELECT COUNT(*) FROM TraceEvents WHERE Type = 'Receiving' AND LocationId = '{_to}'"));
        await AssertRefusedAsync(shipment, Code(missing), "NothingExpected");
    }

    [Fact]
    public async Task Only_the_destination_receives_and_only_after_it_was_sent()
    {
        var carton = await CartonAsync();
        var draft = await CreateAsync(_factory, Url, new { fromLocationId = _from, toLocationId = _to });
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_distributor.GetAsync($"{Url}/{Id(draft)}", Token)));
        Assert.Equal(HttpStatusCode.NotFound, await ReceiveAsync(Id(draft)));

        var shipment = await SendAsync(carton);
        Assert.Equal(HttpStatusCode.Forbidden, await ReceiveAsync(shipment, client: _factory));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(
            _factory.PostAsJsonAsync($"{Url}/{shipment}/arrivals", new { code = Code(carton) }, Token)));
        Assert.Equal(HttpStatusCode.Forbidden, await ReceiveAsync(shipment, client: _admin));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(
            _distributor.PostAsync($"{Url}/{shipment}/receive", null, Token)));

        using var other = await api.SignInNewUserAsync(_admin, await CreateCompanyAsync(_admin, "Distributor"));
        Assert.Equal(HttpStatusCode.NotFound, await ReceiveAsync(shipment, client: other));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.GetAsync($"{Url}/{shipment}/units", Token)));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.GetAsync($"{Url}/{shipment}/extras", Token)));
    }

    [Fact]
    public async Task The_same_click_twice_receives_once_and_a_colleague_gets_a_clear_answer()
    {
        for (var round = 0; round < 5; round++)
        {
            var carton = await CartonAsync();
            var shipment = await SendAsync(carton);
            await ArriveAsync(shipment, Code(carton));

            var key = Guid.NewGuid();
            var answers = await Task.WhenAll(ReceiveAsync(shipment, key), ReceiveAsync(shipment, key));
            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer));
            Assert.Equal(HttpStatusCode.OK, await ReceiveAsync(shipment, key));
            Assert.Equal(HttpStatusCode.Conflict, await ReceiveAsync(shipment));
            Assert.Equal(1, await ReceivingEventsAsync(carton));
        }
    }

    [Fact]
    public async Task Two_users_finish_at_the_same_moment_and_only_one_succeeds()
    {
        using var colleague = await api.SignInNewUserAsync(_admin, _distributorId);
        for (var round = 0; round < 5; round++)
        {
            var carton = await CartonAsync();
            var shipment = await SendAsync(carton);
            await ArriveAsync(shipment, Code(carton));

            var answers = await Task.WhenAll(ReceiveAsync(shipment), ReceiveAsync(shipment, client: colleague));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], answers.Order());
            Assert.Equal(1, await ReceivingEventsAsync(carton));
        }
    }

    [Fact]
    public async Task A_scan_at_the_moment_of_finishing_is_never_lost()
    {
        for (var round = 0; round < 5; round++)
        {
            var (first, second) = (await CartonAsync(), await CartonAsync());
            var shipment = await SendAsync(first, second);
            await ArriveAsync(shipment, Code(first));

            var finishing = ReceiveAsync(shipment);
            var scan = await ArriveAsync(shipment, Code(second));
            Assert.Equal(HttpStatusCode.OK, await finishing);

            // In time or late, but the carton is here, once.
            Assert.True(Accepted(scan));
            Assert.Equal("Received", await UnitStatusAsync(second));
            Assert.Equal(1, await ReceivingEventsAsync(second));
            Assert.Equal(scan.GetProperty("isLate").GetBoolean() ? "ReceivedWithDifferences" : "Received",
                (await GetAsync(_distributor, shipment)).GetProperty("status").GetString());
        }
    }

    [Fact]
    public async Task The_distributor_sends_received_goods_on_but_not_an_expired_batch()
    {
        var onPallet = await CartonAsync();
        var pallet = await PalletAsync(onPallet);
        var loose = await CartonAsync();
        var shipment = await SendAsync(pallet, loose);
        await ArriveAsync(shipment, Code(pallet));
        await ArriveAsync(shipment, Code(loose));
        Assert.Equal(HttpStatusCode.OK, await ReceiveAsync(shipment));

        var pharmacyId = await CreateCompanyAsync(_admin, "Pharmacy");
        var shop = await CreateLocationAsync(_admin, pharmacyId);
        var next = await CreateAsync(_distributor, Url, new { fromLocationId = _to, toLocationId = shop });
        var scans = $"{Url}/{Id(next)}/scans";
        var refused = await CreateAsync(_distributor, scans, new { code = Code(onPallet) });
        Assert.Equal("OnPallet", refused.GetProperty("refusal").GetString());
        Assert.True(Accepted(await CreateAsync(_distributor, scans, new { code = Code(loose) })));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_distributor.PostAsync($"{Url}/{Id(next)}/ship", null, Token)));

        using var pharmacy = await api.SignInNewUserAsync(_admin, pharmacyId);
        Assert.True(Accepted(await CreateAsync(pharmacy, $"{Url}/{Id(next)}/arrivals", new { code = Code(loose) })));
        Assert.Equal(HttpStatusCode.OK, await ReceiveAsync(Id(next), client: pharmacy));

        // The batch is inside the cartons of a pallet that another company packed.
        await SqlAsync($"UPDATE Batches SET ExpiryDate = CAST(SYSUTCDATETIME() AS date) WHERE Id = '{_batch}'");
        var last = await CreateAsync(_distributor, Url, new { fromLocationId = _to, toLocationId = shop });
        refused = await CreateAsync(_distributor, $"{Url}/{Id(last)}/scans", new { code = Code(pallet) });
        Assert.Equal("Expired", refused.GetProperty("refusal").GetString());
    }

    [Fact]
    public async Task A_company_receives_at_its_own_other_place()
    {
        var warehouse = await CreateLocationAsync(_admin, _factoryId);
        var carton = await CartonAsync();
        var pallet = await PalletAsync(carton);
        var loose = await CartonAsync();
        var draft = await CreateAsync(_factory, Url, new { fromLocationId = _from, toLocationId = warehouse });
        Assert.Empty(await IdsAsync(_factory, $"{Url}?direction=Incoming"));
        await AssertRefusedAsync(Id(draft), Code(loose), "NothingExpected", _factory);

        var shipment = await SendAsync(warehouse, pallet, loose);
        Assert.Equal([shipment], await IdsAsync(_factory, $"{Url}?direction=Incoming"));
        await ArriveAsync(shipment, Code(pallet), _factory);
        await ArriveAsync(shipment, Code(loose), _factory);
        Assert.Equal(HttpStatusCode.OK, await ReceiveAsync(shipment, client: _factory));

        // All of it is at the new place now, and can be packed there.
        Assert.Empty(await IdsAsync(_factory, $"/api/v1/cartons?locationId={_from}"));
        Assert.Equal(2, (await IdsAsync(_factory, $"/api/v1/cartons?status=Closed&locationId={warehouse}")).Count);
        Assert.Equal([Id(pallet)], await IdsAsync(_factory, $"/api/v1/pallets?status=Closed&locationId={warehouse}"));
        var open = await CreateAsync(_factory, "/api/v1/pallets", new { locationId = warehouse });
        Assert.True(Accepted(await CreateAsync(_factory, $"/api/v1/pallets/{Id(open)}/scans", new { code = Code(loose) })));
    }

    [Fact]
    public async Task Both_companies_get_news_and_the_same_message_twice_is_one_notice()
    {
        var (here, missing) = (await CartonAsync(), await CartonAsync());
        var shipment = await SendAsync(here, missing);
        await WaitForNewsAsync(_distributor, "OnTheWay");
        await ArriveAsync(shipment, Code(here));
        await ReceiveAsync(shipment);
        await WaitForNewsAsync(_factory, "ReceivedWithDifferences");
        await ArriveAsync(shipment, Code(missing));
        await WaitForNewsAsync(_factory, "LateArrival", "ReceivedWithDifferences");
        await WaitForNewsAsync(_distributor, "OnTheWay");

        // The same message twice, then another one. When the last one is there, both came through.
        var twice = News(shipment, "Received");
        await PublishAsync(twice, twice, News(shipment, "LateArrival"));
        await WaitForNewsAsync(_factory, "LateArrival", "Received", "LateArrival", "ReceivedWithDifferences");
    }

    [Fact]
    public async Task While_RabbitMQ_is_down_a_shipment_leaves_and_the_news_come_later()
    {
        await api.RabbitMqCommandAsync("stop_app");
        Guid shipment;
        try
        {
            shipment = await SendAsync(await CartonAsync());
            await Task.Delay(TimeSpan.FromSeconds(2), Token);
            Assert.Equal("InTransit", (await GetAsync(_factory, shipment)).GetProperty("status").GetString());
            Assert.Empty(await NewsAsync(_distributor));
            Assert.Equal(1, await SqlAsync(
                $"SELECT COUNT(*) FROM OutboxMessages WHERE SentAt IS NULL AND Content LIKE '%{shipment}%'"));
        }
        finally
        {
            await api.RabbitMqCommandAsync("start_app");
        }

        await WaitForNewsAsync(_distributor, "OnTheWay");
        Assert.Equal(0, await SqlAsync($"SELECT COUNT(*) FROM OutboxMessages WHERE SentAt IS NULL AND Content LIKE '%{shipment}%'"));
    }

    private static Guid Id(JsonElement item) => item.GetProperty("id").GetGuid();

    private static string Code(JsonElement unit) => unit.GetProperty("sscc").GetString()!;

    private static bool Accepted(JsonElement answer) => answer.GetProperty("accepted").GetBoolean();

    private Task<Guid> SendAsync(params JsonElement[] units) => SendAsync(_to, units);

    private async Task<Guid> SendAsync(Guid to, params JsonElement[] units)
    {
        var shipment = Id(await CreateAsync(_factory, Url, new { fromLocationId = _from, toLocationId = to }));
        foreach (var unit in units)
        {
            Assert.True(Accepted(await CreateAsync(_factory, $"{Url}/{shipment}/scans", new { code = Code(unit) })));
        }

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_factory.PostAsync($"{Url}/{shipment}/ship", null, Token)));
        return shipment;
    }

    private Task<JsonElement> ArriveAsync(Guid shipment, string code, HttpClient? client = null) =>
        CreateAsync(client ?? _distributor, $"{Url}/{shipment}/arrivals", new { code });

    private async Task<HttpStatusCode> ReceiveAsync(Guid shipment, Guid? key = null, HttpClient? client = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Url}/{shipment}/receive");
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return await StatusAsync((client ?? _distributor).SendAsync(request, Token));
    }

    private async Task<JsonElement> AssertRefusedAsync(
        Guid shipment, string code, string refusal, HttpClient? client = null)
    {
        var answer = await ArriveAsync(shipment, code, client);
        Assert.False(Accepted(answer));
        Assert.Equal(refusal, answer.GetProperty("refusal").GetString());
        return answer;
    }

    private static Task<JsonElement> GetAsync(HttpClient client, Guid shipment) =>
        client.GetFromJsonAsync<JsonElement>($"{Url}/{shipment}", Token);

    private static async Task<IReadOnlyList<JsonElement>> UnitsAsync(HttpClient client, Guid shipment) =>
        [.. (await client.GetFromJsonAsync<JsonElement>($"{Url}/{shipment}/units", Token)).GetProperty("items").EnumerateArray()];

    private async Task<int> ExtrasAsync(Guid shipment) =>
        (await _factory.GetFromJsonAsync<JsonElement>($"{Url}/{shipment}/extras", Token)).GetProperty("total").GetInt32();

    private Task<int> ReceivingEventsAsync(JsonElement unit) => SqlAsync(
        "SELECT COUNT(*) FROM TraceEventItems item JOIN TraceEvents trace ON trace.Id = item.EventId " +
        $"WHERE trace.Type = 'Receiving' AND item.UnitId = '{Id(unit)}'");

    private async Task<string> UnitStatusAsync(JsonElement unit) =>
        (await ScalarAsync($"SELECT Status FROM LogisticUnits WHERE Id = '{Id(unit)}'")).ToString()!;

    private static async Task<IReadOnlyList<string>> NewsAsync(HttpClient client) =>
        [.. (await client.GetFromJsonAsync<JsonElement>($"{Url}/notices", Token)).GetProperty("items").EnumerateArray()
            .Select(notice => notice.GetProperty("type").GetString()!)];

    private static async Task WaitForNewsAsync(HttpClient client, params string[] newestFirst)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if ((await NewsAsync(client)).Order().SequenceEqual(newestFirst.Order()))
            {
                return;
            }

            await Task.Delay(200, Token);
        }

        Assert.Equal(newestFirst.Order(), (await NewsAsync(client)).Order());
    }

    private string News(Guid shipment, string type) => JsonSerializer.Serialize(new
    {
        id = Guid.NewGuid(),
        companyId = _factoryId,
        shipmentId = shipment,
        type,
        happenedAt = DateTimeOffset.UtcNow,
    });

    private async Task PublishAsync(params string[] messages)
    {
        await using var rabbit = await new ConnectionFactory { Uri = new Uri(api.RabbitMqUrl) }.CreateConnectionAsync(Token);
        await using var channel = await rabbit.CreateChannelAsync(cancellationToken: Token);
        foreach (var message in messages)
        {
            await channel.BasicPublishAsync("", NewsQueue, Encoding.UTF8.GetBytes(message), Token);
        }
    }

    /// <summary>A closed carton with one good box.</summary>
    private async Task<JsonElement> CartonAsync()
    {
        var carton = await CreateAsync(_factory, "/api/v1/cartons", new { locationId = _from });
        Assert.True(Accepted(await CreateAsync(
            _factory, $"/api/v1/cartons/{Id(carton)}/scans", new { code = _serials.Dequeue() })));
        return await CloseAsync("cartons", carton);
    }

    private async Task<JsonElement> PalletAsync(params JsonElement[] cartons)
    {
        var pallet = await CreateAsync(_factory, "/api/v1/pallets", new { locationId = _from });
        foreach (var carton in cartons)
        {
            Assert.True(Accepted(await CreateAsync(
                _factory, $"/api/v1/pallets/{Id(pallet)}/scans", new { code = Code(carton) })));
        }

        return await CloseAsync("pallets", pallet);
    }

    private async Task<JsonElement> CloseAsync(string kind, JsonElement unit)
    {
        using var closed = await _factory.PostAsync($"/api/v1/{kind}/{Id(unit)}/close", null, Token);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        return await closed.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    private async Task<int> SqlAsync(string command) => Convert.ToInt32(await ScalarAsync(command), null);

    private async Task<object> ScalarAsync(string command)
    {
        var database = new SqlConnectionStringBuilder(api.SqlServerUrl) { InitialCatalog = "PharmaTrace" };
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(Token);
        await using var sql = new SqlCommand(command, connection);
        return (await sql.ExecuteScalarAsync(Token))!;
    }
}
