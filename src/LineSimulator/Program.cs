using Grpc.Core;

namespace PharmaTrace.LineSimulator;

/// <summary>A fake production line with a camera.</summary>
internal static class LineProgram
{
    private static async Task<int> Main(string[] args)
    {
        // Ctrl+C stops the line. Run it again to continue with the boxes that are still waiting.
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, pressed) =>
        {
            pressed.Cancel = true;
            stop.Cancel();
        };

        try
        {
            var settings = LineSettings.Read(args);
            using var app = new AppClient(settings);
            await using var sender = new ResultSender(settings.RabbitMq);
            await new ProductionRun(app, sender, settings, Console.WriteLine).RunAsync(stop.Token);
            return 0;
        }
        catch (Exception) when (stop.IsCancellationRequested)
        {
            Console.WriteLine("The line stopped. Run it again to continue.");
            return 0;
        }
        catch (LineException problem)
        {
            Console.Error.WriteLine(problem.Message);
            return 1;
        }
        catch (RpcException problem) when (problem.StatusCode is StatusCode.PermissionDenied or StatusCode.Unauthenticated)
        {
            Console.Error.WriteLine("This user cannot run a line. Use a factory operator who already changed their password.");
            return 1;
        }
    }
}
