using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PharmaTrace.Infrastructure.Persistence;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PharmaTrace.Infrastructure.Messaging;

/// <summary>
/// Reads the messages of one RabbitMQ queue. A message leaves the queue only after its work is saved.
/// So a message can arrive twice, but it is never lost.
/// </summary>
internal abstract partial class QueueConsumer<TMessage>(
    string queue, string connectionString, IServiceScopeFactory scopes, ILogger logger) : BackgroundService
{
    /// <summary>Messages that can never work wait here for a person (a dead letter queue).</summary>
    private readonly string _problemQueue = $"{queue}.problems";

    private const int MaximumFailures = 3;
    private const int MessagesInMemory = 100;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly ConnectionFactory _factory = new()
    {
        Uri = new Uri(connectionString),
        AutomaticRecoveryEnabled = false, // The loop below connects again. One way is easier to follow than two.
    };

    /// <summary>Does the work of one message. Returns null when it is done, or the reason why it can never work.</summary>
    protected abstract Task<string?> HandleAsync(
        IServiceProvider services, TMessage message, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReadUntilDisconnectedAsync(stoppingToken);
                LogDisconnected(queue, null);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogDisconnected(queue, exception);
            }

            await Task.Delay(Pause, stoppingToken);
        }
    }

    private async Task ReadUntilDisconnectedAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _factory.CreateConnectionAsync(queue, stoppingToken);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            stoppingToken);

        foreach (var name in new[] { queue, _problemQueue })
        {
            await channel.QueueDeclareAsync(
                name, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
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
                await AnswerAsync(channel, message, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // The answer did not reach RabbitMQ. Connect again, then the message comes back.
                LogDisconnected(queue, exception);
                disconnected.TrySetResult();
            }
        };
        await channel.BasicConsumeAsync(queue, autoAck: false, consumer, stoppingToken);

        await disconnected.Task.WaitAsync(stoppingToken);
    }

    private async Task AnswerAsync(IChannel channel, BasicDeliverEventArgs message, CancellationToken stoppingToken)
    {
        var problem = await TryHandleAsync(message.Body, stoppingToken);
        if (problem is not null)
        {
            LogProblem(queue, problem);
            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                Headers = new Dictionary<string, object?> { ["problem"] = problem },
            };
            await channel.BasicPublishAsync(
                exchange: "", _problemQueue, mandatory: true, properties, message.Body, stoppingToken);
        }

        await channel.BasicAckAsync(message.DeliveryTag, multiple: false, stoppingToken);
    }

    private async Task<string?> TryHandleAsync(ReadOnlyMemory<byte> body, CancellationToken stoppingToken)
    {
        TMessage message;
        try
        {
            message = JsonSerializer.Deserialize<TMessage>(body.Span, Json) ?? throw new JsonException("Empty message.");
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
                return await HandleAsync(scope.ServiceProvider, message, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailure(queue, exception);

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

    [LoggerMessage(LogLevel.Warning, "Queue {Queue}: RabbitMQ is disconnected. Trying again.")]
    private partial void LogDisconnected(string queue, Exception? exception);

    [LoggerMessage(LogLevel.Warning, "Queue {Queue}: a message was not saved. Trying again.")]
    private partial void LogFailure(string queue, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Queue {Queue}: a message went to the problem queue: {Problem}")]
    private partial void LogProblem(string queue, string problem);
}
