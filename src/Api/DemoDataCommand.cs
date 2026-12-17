using PharmaTrace.Infrastructure.Demo;

namespace PharmaTrace.Api;

/// <summary>"dotnet run --project src/Api -- demo-data" adds invented data and stops.</summary>
internal static class DemoDataCommand
{
    public static bool IsRequested(string[] args) => args is ["demo-data"];

    public static async Task<int> RunAsync(WebApplication app)
    {
        // Every demo user has a known password, so this must never run on a real server.
        if (!app.Environment.IsDevelopment())
        {
            Console.Error.WriteLine("Demo data is only for your own computer (the Development environment).");
            return 1;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var result = await DemoData.AddAsync(scope.ServiceProvider, CancellationToken.None);

        Console.WriteLine($"Demo data is ready. New rows: {result.AddedRows}.");
        Console.WriteLine("Sign in with one of these emails and your local Admin password (FirstAdmin:Password):");
        foreach (var email in result.Users)
        {
            Console.WriteLine($"  {email}");
        }

        return 0;
    }
}
