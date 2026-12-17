using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Grpc.Core;
using Grpc.Net.Client;
using PharmaTrace.Line.V1;

namespace PharmaTrace.LineSimulator;

/// <summary>Asks PharmaTrace for work over gRPC. It signs in as the operator who starts the line.</summary>
internal sealed class AppClient : IDisposable
{
    // An access token lives for 15 minutes.
    private static readonly TimeSpan LoginLifetime = TimeSpan.FromMinutes(10);

    private readonly LineSettings _settings;
    private readonly HttpClient _http;
    private readonly GrpcChannel _channel;
    private readonly ProductionLine.ProductionLineClient _line;
    private Metadata _headers = [];
    private DateTimeOffset _loginUntil;

    /// <param name="handler">Only for tests, which run the app in memory.</param>
    public AppClient(LineSettings settings, HttpMessageHandler? handler = null)
    {
        _settings = settings;
        _http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _http.BaseAddress = new Uri(settings.AppUrl);
        _channel = GrpcChannel.ForAddress(settings.GrpcUrl, new GrpcChannelOptions { HttpHandler = handler });
        _line = new ProductionLine.ProductionLineClient(_channel);
    }

    public async Task<IReadOnlyList<WaitingBatch>> ListBatchesAsync(CancellationToken cancellationToken)
    {
        await SignInAsync(cancellationToken);
        var reply = await _line.ListWaitingBatchesAsync(
            new ListWaitingBatchesRequest(), _headers, cancellationToken: cancellationToken);
        return reply.Batches;
    }

    public async Task<IReadOnlyList<WaitingBox>> GetBoxesAsync(
        WaitingBatch batch, long afterId, CancellationToken cancellationToken)
    {
        await SignInAsync(cancellationToken);
        var reply = await _line.GetWaitingBoxesAsync(
            new GetWaitingBoxesRequest { BatchId = batch.BatchId, AfterId = afterId, Count = 500 },
            _headers, cancellationToken: cancellationToken);
        return reply.Boxes;
    }

    public void Dispose()
    {
        _channel.Dispose();
        _http.Dispose();
    }

    private async Task SignInAsync(CancellationToken cancellationToken)
    {
        if (TimeProvider.System.GetUtcNow() < _loginUntil)
        {
            return;
        }

        using var response = await _http.PostAsJsonAsync(
            "/api/v1/auth/login", new { _settings.Email, _settings.Password }, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
        {
            throw new LineException("The email or password of the line is wrong. See appsettings.Development.json.");
        }

        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        _headers = new Metadata { { "Authorization", $"Bearer {session.GetProperty("accessToken").GetString()}" } };
        _loginUntil = TimeProvider.System.GetUtcNow() + LoginLifetime;
    }
}
