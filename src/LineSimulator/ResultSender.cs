using System.Text.Json;
using RabbitMQ.Client;

namespace PharmaTrace.LineSimulator;

/// <summary>The app reads the same four names. The integration tests check that both sides fit.</summary>
internal sealed record BoxResult(string ProductId, string Serial, bool IsGood, DateTimeOffset CheckedAt);

internal sealed class ResultSender(string connectionString) : IAsyncDisposable
{
    private const string Queue = "line.box-results";

    private readonly ConnectionFactory _factory = new()
    {
        Uri = new Uri(connectionString),
        AutomaticRecoveryEnabled = false, // The next send connects again.
    };

    private IConnection? _connection;
    private IChannel? _channel;

    /// <summary>Returns only after RabbitMQ has the message safely on its disk.</summary>
    public async Task SendAsync(BoxResult result, CancellationToken cancellationToken)
    {
        try
        {
            _channel ??= await ConnectAsync(cancellationToken);
            await _channel.BasicPublishAsync(
                exchange: "", Queue, mandatory: true,
                new BasicProperties { Persistent = true, ContentType = "application/json" },
                JsonSerializer.SerializeToUtf8Bytes(result, JsonSerializerOptions.Web), cancellationToken);
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        var (channel, connection) = (_channel, _connection);
        (_channel, _connection) = (null, null);
        if (channel is not null)
        {
            await channel.DisposeAsync();
        }

        if (connection is not null)
        {
            await connection.DisposeAsync();
        }
    }

    private async Task<IChannel> ConnectAsync(CancellationToken cancellationToken)
    {
        _connection = await _factory.CreateConnectionAsync("line-simulator", cancellationToken);
        return await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
    }
}
