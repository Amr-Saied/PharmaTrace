using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Infrastructure.Persistence;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PharmaTrace.Infrastructure.Serialization;

/// <summary>
/// Reads the box results of the production line from RabbitMQ. A message leaves the queue only after
/// its result is saved. So a message can arrive twice, but it is never lost.
/// </summary>
internal sealed partial class BoxResultConsumer(
    string connectionString, IServiceScopeFactory scopes, ILogger<BoxResultConsumer> logger) : BackgroundService
{
    private const string ResultQueue = "line.box-results";

    /// <summary>Messages that can never work wait here for a person (a dead letter queue).</summary>
    private const string ProblemQueue = "line.box-results.problems";

    private const int MaximumFailures = 3;
    private const int MessagesInMemory = 100;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly ConnectionFactory _factory = new()
    {
        Uri = new Uri(connectionString),
        AutomaticRecoveryEnabled = false, // The loop below connects again. One way is easier to follow than two.
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReadUntilDisconnectedAsync(stoppingToken);
                LogDisconnected(null);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogDisconnected(exception);
            }

            await Task.Delay(Pause, stoppingToken);
        }
    }

    private async Task ReadUntilDisconnectedAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _factory.CreateConnectionAsync("box-results", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            stoppingToken);

        foreach (var queue in new[] { ResultQueue, ProblemQueue })
        {
            await channel.QueueDeclareAsync(
                queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        }

        await channel.BasicQosAsync(0, MessagesInMemory, global: false, stoppingToken);

        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            disconnected.TrySetResult();
            return Task.CompletedTask;
        };

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, message) =>
        {
            try
            {
                await HandleAsync(channel, message, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // The answer did not reach RabbitMQ. Connect again, then the message comes back.
                LogDisconnected(exception);
                disconnected.TrySetResult();
            }
        };
        await channel.BasicConsumeAsync(ResultQueue, autoAck: false, consumer, stoppingToken);

        await disconnected.Task.WaitAsync(stoppingToken);
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs message, CancellationToken stoppingToken)
    {
        var problem = await RecordAsync(message.Body, stoppingToken);
        if (problem is not null)
        {
            LogProblem(problem);
            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                Headers = new Dictionary<string, object?> { ["problem"] = problem },
            };
            await channel.BasicPublishAsync(
                exchange: "", ProblemQueue, mandatory: true, properties, message.Body, stoppingToken);
        }

        await channel.BasicAckAsync(message.DeliveryTag, multiple: false, stoppingToken);
    }

    /// <summary>Returns null when the message is done, or the reason why it can never work.</summary>
    private async Task<string?> RecordAsync(ReadOnlyMemory<byte> body, CancellationToken stoppingToken)
    {
        BoxCheck check;
        try
        {
            check = JsonSerializer.Deserialize<BoxCheck>(body.Span, Json) ?? throw new JsonException("Empty message.");
        }
        catch (JsonException)
        {
            return "The message cannot be read.";
        }

        var failures = 0;
        while (true)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var line = scope.ServiceProvider.GetRequiredService<ProductionLineService>();
                return await line.RecordCheckAsync(check, stoppingToken) switch
                {
                    null => "No box has this serial.",
                    CheckOutcome.DifferentResult => "The box already has the other result.",
                    _ => null,
                };
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailure(exception);

                // While the database is down, every message fails. Then we only wait, and lose nothing.
                if (await DatabaseAnswersAsync(stoppingToken) && ++failures == MaximumFailures)
                {
                    return $"Failed {MaximumFailures} times: {exception.GetType().Name}.";
                }

                await Task.Delay(Pause, stoppingToken);
            }
        }
    }

    private async Task<bool> DatabaseAnswersAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>()
            .Database.CanConnectAsync(stoppingToken);
    }

    [LoggerMessage(LogLevel.Warning, "RabbitMQ is disconnected. Trying again.")]
    private partial void LogDisconnected(Exception? exception);

    [LoggerMessage(LogLevel.Warning, "A box result was not saved. Trying again.")]
    private partial void LogFailure(Exception exception);

    [LoggerMessage(LogLevel.Warning, "A box result went to the problem queue: {Problem}")]
    private partial void LogProblem(string problem);
}
