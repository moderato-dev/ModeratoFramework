using ModeratoApp.Composition;

namespace ModeratoApp.Worker;

/// <summary>
/// The worker host: the same modules as the web host, their subscriptions (Service Bus) and jobs (Hangfire), no HTTP. A namespaced
/// entry point: the convention tests reference this project next to the web host and its global <c>Program</c>.
/// </summary>
public static class Program
{
    /// <summary>Runs the worker until it is stopped.</summary>
    /// <param name="args">The command line.</param>
    /// <returns>A task that completes when the worker has stopped.</returns>
    public static async Task Main(string[] args)
    {
        using var host = CreateBuilder(args).Build();
        await host.RunAsync();
    }

    /// <summary>The worker host's builder, for <see cref="Main"/> and the tests.</summary>
    /// <param name="args">The command line.</param>
    /// <returns>The builder with the app's composition.</returns>
    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.AddAppComposition(HostKind.Worker);
        return builder;
    }
}
