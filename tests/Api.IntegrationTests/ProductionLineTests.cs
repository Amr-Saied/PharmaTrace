using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Grpc.Core;
using Microsoft.Data.SqlClient;
using PharmaTrace.LineSimulator;
using RabbitMQ.Client;
using static PharmaTrace.Api.IntegrationTests.Steps;

namespace PharmaTrace.Api.IntegrationTests;

/// <summary>Runs the real simulator against the real API and RabbitMQ.</summary>
[Collection(SharedApi.Name)]
public sealed class ProductionLineTests(ApiFixture api) : IAsyncLifetime
{
    private const string ProblemQueue = "line.box-results.problems";
    private HttpClient _admin = null!;
    private HttpClient _factory = null!;
    private string _email = null!;
    private Guid _product;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _admin = await api.SignInAdminAsync();
        (_factory, _email) = await SignInOperatorAsync("Factory");
        _product = await CreateProductAsync(_factory);
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _factory.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Sending_every_result_twice_gives_the_same_numbers()
    {
        var batch = await StartBatchAsync(300);

        var totals = await RunLineAsync(badPercent: 10, duplicatePercent: 100);

        Assert.NotNull(totals);
        Assert.Equal(300, totals.Good + totals.Bad);
        Assert.Equal(300, totals.SentTwice);
        Assert.InRange(totals.Bad, 1, 100);
        await WaitForProgressAsync(batch, totals.Good, totals.Bad, 0);
        Assert.Null(await RunLineAsync()); // Nothing is left to print.
    }

    [Fact]
    public async Task The_line_continues_with_the_waiting_boxes()
    {
        var batch = await StartBatchAsync(40);
        var serials = await SerialsAsync(batch);
        await PublishAsync([.. serials.Take(15).Select(serial => Result(serial, true))]);
        await WaitForProgressAsync(batch, 15, 0, 25);

        var totals = await RunLineAsync(badPercent: 0);

        Assert.Equal(25, totals!.Good);
        await WaitForProgressAsync(batch, 40, 0, 0);
    }

    [Fact]
    public async Task Wrong_messages_go_to_the_problem_queue_and_change_nothing()
    {
        var batch = await StartBatchAsync(2);
        var serials = await SerialsAsync(batch);
        await using var rabbit = await ConnectAsync();
        await using var channel = await rabbit.CreateChannelAsync(cancellationToken: Token);
        await channel.QueuePurgeAsync(ProblemQueue, Token);

        await PublishAsync(
            Result(serials[0], true),
            Result(serials[0], false),
            Result("UNKNOWN-0001", true),
            """{ "serial": "only this" }""",
            "not json",
            Result(serials[1], false));
        await WaitForProgressAsync(batch, 1, 1, 0);

        var problems = new List<string>();
        while (await channel.BasicGetAsync(ProblemQueue, autoAck: true, Token) is { } message)
        {
            problems.Add(Encoding.UTF8.GetString((byte[])message.BasicProperties.Headers!["problem"]!));
        }

        Assert.Equal(
            [
                "The box already has the other result.",
                "No box has this serial.",
                "The message cannot be read.",
                "The message cannot be read.",
            ],
            problems);
    }

    [Fact]
    public async Task Results_wait_while_the_database_is_down()
    {
        var batch = await StartBatchAsync(5);
        var serials = await SerialsAsync(batch);

        await RunSqlAsync("ALTER DATABASE PharmaTrace SET OFFLINE WITH ROLLBACK IMMEDIATE");
        try
        {
            await PublishAsync([.. serials.Select(serial => Result(serial, true))]);

            // Longer than three tries of the app.
            await Task.Delay(TimeSpan.FromSeconds(12), Token);
        }
        finally
        {
            await RunSqlAsync("ALTER DATABASE PharmaTrace SET ONLINE");
            SqlConnection.ClearAllPools(); // The pool remembers the failure for up to a minute.
        }

        await WaitForProgressAsync(batch, 5, 0, 0);
    }

    [Fact]
    public async Task Only_an_operator_of_the_factory_can_run_its_line()
    {
        await StartBatchAsync(5);
        var (otherFactory, otherEmail) = await SignInOperatorAsync("Factory");
        var (pharmacy, pharmacyEmail) = await SignInOperatorAsync("Pharmacy");
        using (otherFactory)
        using (pharmacy)
        {
            Assert.Null(await RunLineAsync(email: otherEmail));
            var refused = await Assert.ThrowsAsync<RpcException>(() => RunLineAsync(email: pharmacyEmail));
            Assert.Equal(StatusCode.PermissionDenied, refused.StatusCode);
        }

        await Assert.ThrowsAsync<LineException>(() => RunLineAsync(email: "nobody@company.test"));
    }

    [Fact]
    public async Task Other_companies_do_not_see_the_progress()
    {
        var batch = await StartBatchAsync(5);
        var (otherFactory, _) = await SignInOperatorAsync("Factory");
        using (otherFactory)
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(_admin.GetAsync(ProgressUrl(batch), Token)));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(otherFactory.GetAsync(ProgressUrl(batch), Token)));
        }
    }

    [Fact]
    public async Task Only_the_factory_and_the_admin_get_the_live_signal()
    {
        var batch = await StartBatchAsync(1);
        var (otherFactory, _) = await SignInOperatorAsync("Factory");
        using (otherFactory)
        {
            using var own = await ListenAsync(_factory);
            using var admin = await ListenAsync(_admin);
            using var other = await ListenAsync(otherFactory);
            await Assert.ThrowsAnyAsync<Exception>(() => ListenAsync(api.CreateHttpsClient()));

            await PublishAsync(Result((await SerialsAsync(batch))[0], true));

            // The Admin also gets the signals of other tests, so wait for the one of this batch.
            var signal = $"\"batchChanged\",\"arguments\":[\"{batch}\"]";
            await ReadUntilAsync(own, signal).WaitAsync(TimeSpan.FromSeconds(10), Token);
            await ReadUntilAsync(admin, signal).WaitAsync(TimeSpan.FromSeconds(10), Token);

            // The signal was sent already, so the other factory would have it by now.
            await Assert.ThrowsAsync<TimeoutException>(
                () => ReadUntilAsync(other, signal).WaitAsync(TimeSpan.FromSeconds(2), Token));
        }
    }

    /// <summary>The first steps of the SignalR protocol, as a browser does them.</summary>
    private async Task<WebSocket> ListenAsync(HttpClient client)
    {
        var token = client.DefaultRequestHeaders.Authorization?.Parameter;
        var socket = await api.Server.CreateWebSocketClient().ConnectAsync(
            new Uri($"wss://localhost/hubs/production?access_token={token}"), Token);
        await socket.SendAsync(
            Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"),
            WebSocketMessageType.Text, endOfMessage: true, Token);
        Assert.Equal("{}\u001e", await ReadAsync(socket));
        return socket;
    }

    private static async Task ReadUntilAsync(WebSocket socket, string text)
    {
        while (!(await ReadAsync(socket)).Contains(text, StringComparison.Ordinal))
        {
        }
    }

    private static async Task<string> ReadAsync(WebSocket socket)
    {
        var buffer = new byte[4_096];
        var received = await socket.ReceiveAsync(buffer, Token);
        return Encoding.UTF8.GetString(buffer, 0, received.Count);
    }

    private async Task<(HttpClient Client, string Email)> SignInOperatorAsync(string companyType) =>
        await api.SignInOperatorAsync(_admin, await CreateCompanyAsync(_admin, companyType));

    private async Task<Guid> StartBatchAsync(int quantity)
    {
        var batch = await CreateBatchAsync(_factory, _product, quantity: quantity);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(
            _factory.PostAsync($"/api/v1/batches/{batch}/start", null, Token)));
        return batch;
    }

    private async Task<string[]> SerialsAsync(Guid batch)
    {
        var page = await _factory.GetFromJsonAsync<JsonElement>($"/api/v1/batches/{batch}/boxes?pageSize=100", Token);
        return [.. page.GetProperty("items").EnumerateArray().Select(box => box.GetProperty("serial").GetString()!)];
    }

    private async Task<RunTotals?> RunLineAsync(int badPercent = 2, int duplicatePercent = 10, string? email = null)
    {
        var settings = new LineSettings
        {
            AppUrl = "https://localhost",
            GrpcUrl = "https://localhost",
            RabbitMq = api.RabbitMqUrl,
            Email = email ?? _email,
            Password = NewPassword,
            BoxesPerSecond = 1_000,
            BadPercent = badPercent,
            DuplicatePercent = duplicatePercent,
        };
        using var app = new AppClient(settings, api.Server.CreateHandler());
        await using var sender = new ResultSender(settings.RabbitMq);
        return await new ProductionRun(app, sender, settings, _ => { }).RunAsync(Token);
    }

    private string Result(string serial, bool isGood) =>
        JsonSerializer.Serialize(new { productId = _product, serial, isGood, checkedAt = DateTimeOffset.UtcNow });

    private async Task PublishAsync(params string[] messages)
    {
        await using var rabbit = await ConnectAsync();
        await using var channel = await rabbit.CreateChannelAsync(cancellationToken: Token);
        foreach (var message in messages)
        {
            await channel.BasicPublishAsync("", "line.box-results", Encoding.UTF8.GetBytes(message), Token);
        }
    }

    private Task<IConnection> ConnectAsync() =>
        new ConnectionFactory { Uri = new Uri(api.RabbitMqUrl) }.CreateConnectionAsync(Token);

    private async Task RunSqlAsync(string command)
    {
        await using var connection = new SqlConnection(api.SqlServerUrl);
        await connection.OpenAsync(Token);
        await using var sql = new SqlCommand(command, connection);
        await sql.ExecuteNonQueryAsync(Token);
    }

    private static string ProgressUrl(Guid batch) => $"/api/v1/batches/{batch}/progress";

    private async Task WaitForProgressAsync(Guid batch, int good, int bad, int waiting)
    {
        var expected = (good, bad, waiting);
        (int, int, int) seen = default;
        for (var attempt = 0; attempt < 150 && seen != expected; attempt++)
        {
            await Task.Delay(200, Token);
            var now = await _factory.GetFromJsonAsync<JsonElement>(ProgressUrl(batch), Token);
            seen = (now.GetProperty("good").GetInt32(), now.GetProperty("bad").GetInt32(), now.GetProperty("waiting").GetInt32());
        }

        Assert.Equal(expected, seen);
    }
}
