using System.Text.Json;
using Moderato.Auditing;
using Moderato.Localization;
using Moderato.MultiTenancy;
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
