using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moderato.Auditing;
using Moderato.Localization;
#if (!singleTenant)
using Moderato.MultiTenancy;
#endif
using Moderato.ServiceDefaults;

namespace ModeratoApp.Worker;

public static class Program
{
    public static async Task Main(string[] args)
    {
        using var host = CreateBuilder(args).Build();
        await host.RunAsync();
    }

    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.AddModeratoServiceDefaults();
#if (!singleTenant)
        builder.Services.AddModeratoMultiTenancy(builder.Configuration);
#endif
        builder.Services.AddModeratoAuditing();
        // languages.json
        builder.Services.AddModeratoLocalization(localization => localization.BaseLanguage = BaseLanguage());
        builder.AddAppModules();
        AddHealthProbe(builder);
        return builder;
    }

    // The probe of Container Apps: off until Worker:HealthPort is set (ready = the database answers; set env Worker__HealthPort in the worker Container App, see the azure-bicep skill hosting.md; probes on the same port).
    private static void AddHealthProbe(HostApplicationBuilder builder)
    {
        if (builder.Configuration.GetSection(WorkerOptions.Section).Get<WorkerOptions>()?.HealthPort is not { } port)
            return;

        builder.Services.AddHealthChecks().AddReadinessCheck<WorkerDatabaseCheck>("database");
        builder.Services.AddHostedService(
            provider => new WorkerHealthProbe(provider.GetRequiredService<HealthCheckService>(), port));
    }

    private static string BaseLanguage()
    {
        using var document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "languages.json")));
        return document.RootElement.GetProperty("base").GetString()!;
    }
}
