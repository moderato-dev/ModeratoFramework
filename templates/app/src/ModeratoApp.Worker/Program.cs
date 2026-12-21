using System.Text.Json;
using Moderato.Auditing;
using Moderato.Localization;
using Moderato.MultiTenancy;
using Moderato.ServiceDefaults;

namespace ModeratoApp.Worker;

/// <summary>
/// The worker host: the subscriptions (Service Bus) and jobs (Hangfire) of the modules in its AppModules.cs, no HTTP. A
/// namespaced entry point: the convention tests reference this project next to the web host and its global
/// <c>Program</c>.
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
    /// <returns>The builder with the platform and the modules.</returns>
    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.AddModeratoServiceDefaults();
        builder.Services.AddModeratoMultiTenancy(builder.Configuration);
        builder.Services.AddModeratoAuditing();
        // languages.json
        builder.Services.AddModeratoLocalization(localization => localization.BaseLanguage = BaseLanguage());
        builder.AddAppModules();
        return builder;
    }

    private static string BaseLanguage()
    {
        using var document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "languages.json")));
        return document.RootElement.GetProperty("base").GetString()!;
    }
}
