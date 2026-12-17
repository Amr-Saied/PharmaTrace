using Microsoft.Extensions.Configuration;

namespace PharmaTrace.LineSimulator;

/// <summary>A problem that the person at the line can solve. Its text goes to the screen.</summary>
internal sealed class LineException(string message) : Exception(message);

internal sealed record LineSettings
{
    public required string AppUrl { get; init; }

    public required string GrpcUrl { get; init; }

    public required string RabbitMq { get; init; }

    /// <summary>A factory operator.</summary>
    public required string Email { get; init; }

    public required string Password { get; init; }

    /// <summary>The batch number. Without it, the line takes the oldest started batch.</summary>
    public string? Batch { get; init; }

    public int BoxesPerSecond { get; init; } = 50;

    public int BadPercent { get; init; } = 2;

    /// <summary>How many results are sent twice, as a slow network does.</summary>
    public int DuplicatePercent { get; init; } = 10;

    /// <summary>Results for boxes that do not exist. They show the problem queue.</summary>
    public int WrongMessages { get; init; }

    /// <summary>Later sources win: the files, then the command line, such as --BadPercent 20.</summary>
    public static LineSettings Read(string[] args)
    {
        var values = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddCommandLine(args)
            .Build();

        return new LineSettings
        {
            AppUrl = Text("AppUrl"),
            GrpcUrl = Text("GrpcUrl"),
            RabbitMq = Text("RabbitMq"),
            Email = Text("Email"),
            Password = Text("Password"),
            Batch = values["Batch"],
            BoxesPerSecond = Number("BoxesPerSecond", 1, 1_000),
            BadPercent = Number("BadPercent", 0, 100),
            DuplicatePercent = Number("DuplicatePercent", 0, 100),
            WrongMessages = Number("WrongMessages", 0, 100),
        };

        string Text(string name) => values[name] is { Length: > 0 } value
            ? value
            : throw new LineException(
                $"{name} is missing. Copy src/LineSimulator/appsettings.Development.example.json to appsettings.Development.json.");

        int Number(string name, int minimum, int maximum) =>
            int.TryParse(values[name], out var value) && value >= minimum && value <= maximum
                ? value
                : throw new LineException($"{name} must be a number from {minimum} to {maximum}.");
    }
}
