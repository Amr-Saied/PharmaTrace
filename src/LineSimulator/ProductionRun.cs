using System.Diagnostics;
using Grpc.Core;
using PharmaTrace.Line.V1;
using RabbitMQ.Client.Exceptions;

namespace PharmaTrace.LineSimulator;

internal sealed record RunTotals(int Good, int Bad, int SentTwice);

/// <summary>Prints and checks all waiting boxes of one batch.</summary>
internal sealed class ProductionRun(AppClient app, ResultSender sender, LineSettings settings, Action<string> say)
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);

    /// <summary>Returns null if there is no batch to make.</summary>
    public async Task<RunTotals?> RunAsync(CancellationToken cancellationToken)
    {
        var batches = await KeepTryingAsync(() => app.ListBatchesAsync(cancellationToken), cancellationToken);
        var batch = batches.FirstOrDefault(
            batch => settings.Batch is null || batch.BatchNumber.Equals(settings.Batch, StringComparison.OrdinalIgnoreCase));
        if (batch is null)
        {
            say(settings.Batch is null
                ? "No boxes are waiting. Start the production of a batch in the web app first."
                : $"Batch {settings.Batch} has no waiting boxes. Start its production in the web app first.");
            return null;
        }

        say($"Batch {batch.BatchNumber}, {batch.ProductName}: {batch.Waiting:N0} boxes to print.");
        var totals = await PrintAsync(batch, cancellationToken);
        await SendWrongMessagesAsync(batch, cancellationToken);
        say(
            $"Finished: {totals.Good:N0} good, {totals.Bad:N0} bad. {totals.SentTwice:N0} results were sent twice.");
        return totals;
    }

    private async Task<RunTotals> PrintAsync(WaitingBatch batch, CancellationToken cancellationToken)
    {
        var totals = new RunTotals(0, 0, 0);
        var watch = Stopwatch.StartNew();
        var nextReport = TimeSpan.FromSeconds(2);
        long lastId = 0;

        while (await KeepTryingAsync(() => app.GetBoxesAsync(batch, lastId, cancellationToken), cancellationToken)
            is { Count: > 0 } boxes)
        {
            foreach (var box in boxes)
            {
                var due = TimeSpan.FromSeconds((double)(totals.Good + totals.Bad) / settings.BoxesPerSecond);
                if (due - watch.Elapsed is var early && early > TimeSpan.Zero)
                {
                    await Task.Delay(early, cancellationToken);
                }

                var isGood = Camera.IsGood(box.Serial, settings.BadPercent);
                var isSentTwice = Camera.IsSentTwice(box.Serial, settings.DuplicatePercent);
                var result = new BoxResult(batch.ProductId, box.Serial, isGood, TimeProvider.System.GetUtcNow());
                await SendAsync(result, cancellationToken);
                if (isSentTwice)
                {
                    await SendAsync(result, cancellationToken);
                }

                lastId = box.Id;
                totals = new RunTotals(
                    totals.Good + (isGood ? 1 : 0), totals.Bad + (isGood ? 0 : 1), totals.SentTwice + (isSentTwice ? 1 : 0));
                if (watch.Elapsed >= nextReport)
                {
                    say($"{totals.Good:N0} good, {totals.Bad:N0} bad");
                    nextReport = watch.Elapsed + TimeSpan.FromSeconds(2);
                }
            }
        }

        return totals;
    }

    private async Task SendWrongMessagesAsync(WaitingBatch batch, CancellationToken cancellationToken)
    {
        for (var number = 1; number <= settings.WrongMessages; number++)
        {
            await SendAsync(
                new BoxResult(batch.ProductId, $"UNKNOWN-{number:D3}", true, TimeProvider.System.GetUtcNow()),
                cancellationToken);
        }
    }

    private Task<bool> SendAsync(BoxResult result, CancellationToken cancellationToken) =>
        KeepTryingAsync(
            async () =>
            {
                await sender.SendAsync(result, cancellationToken);
                return true;
            },
            cancellationToken);

    /// <summary>A real line does not forget its boxes when the network is down. It waits.</summary>
    private async Task<T> KeepTryingAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                return await work();
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested && IsNoAnswer(exception))
            {
                say(
                    $"No answer from {(exception is RpcException or HttpRequestException ? "PharmaTrace" : "RabbitMQ")}. The line waits and tries again.");
                await Task.Delay(Pause, cancellationToken);
            }
        }
    }

    private static bool IsNoAnswer(Exception exception) => exception
        is RpcException { StatusCode: StatusCode.Unavailable or StatusCode.Internal or StatusCode.Unknown }
        or HttpRequestException or RabbitMQClientException or IOException;
}
