using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PharmaTrace.Infrastructure.Persistence;
using RabbitMQ.Client;

namespace PharmaTrace.Infrastructure.Messaging;

/// <summary>
/// Sends the waiting messages of the outbox to RabbitMQ. While RabbitMQ is down they wait in the
/// database. If the app stops between "sent" and "saved as sent", the message goes out a second
/// time, so every consumer must be safe to run twice.
/// </summary>
internal sealed partial class OutboxSender(
    string connectionString, IServiceScopeFactory scopes, TimeProvider time, ILogger<OutboxSender> logger)
    : BackgroundService
{
    private const int MessagesAtOnce = 100;
    private static readonly TimeSpan PauseWhenEmpty = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PauseAfterProblem = TimeSpan.FromSeconds(3);

    private readonly ConnectionFactory _factory = new()
    {
        Uri = new Uri(connectionString),
        AutomaticRecoveryEnabled = false, // The loop below connects again.
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendUntilProblemAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogProblem(exception);
                await Task.Delay(PauseAfterProblem, stoppingToken);
            }
        }
    }

    private async Task SendUntilProblemAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _factory.CreateConnectionAsync("outbox", stoppingToken);

        // With confirmations, a publish returns only when RabbitMQ has the message.
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            stoppingToken);
        var knownQueues = new HashSet<string>();

        while (true)
        {
            if (await SendWaitingAsync(channel, knownQueues, stoppingToken) == 0)
            {
                await Task.Delay(PauseWhenEmpty, stoppingToken);
            }
        }
    }

    private async Task<int> SendWaitingAsync(
        IChannel channel, HashSet<string> knownQueues, CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>();
        var waiting = await db.OutboxMessages
            .Where(message => message.SentAt == null)
            .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id)
            .Take(MessagesAtOnce)
            .ToListAsync(stoppingToken);

        foreach (var message in waiting)
        {
            if (knownQueues.Add(message.Queue))
            {
                await channel.QueueDeclareAsync(
                    message.Queue, durable: true, exclusive: false, autoDelete: false,
                    cancellationToken: stoppingToken);
            }

            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                MessageId = message.Id.ToString(),
            };
            await channel.BasicPublishAsync(
                exchange: "", message.Queue, mandatory: true, properties,
                Encoding.UTF8.GetBytes(message.Content), stoppingToken);
            message.MarkSent(time.GetUtcNow());
            await db.SaveChangesAsync(stoppingToken);
        }

        return waiting.Count;
    }

    [LoggerMessage(LogLevel.Warning, "The outbox cannot send. The messages wait in the database. Trying again.")]
    private partial void LogProblem(Exception exception);
}
