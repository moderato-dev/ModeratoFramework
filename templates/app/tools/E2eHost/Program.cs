using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace E2eHost;

internal static class Entry
{
    public static async Task<int> Main()
    {
        // WebApplicationFactory reads the content root from MvcTestingAppManifest.json in the current directory.
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);

#if (serviceBus)
        var serviceBus = Environment.GetEnvironmentVariable("MODERATO_TEST_SERVICEBUS");
        if (string.IsNullOrWhiteSpace(serviceBus))
        {
            await Console.Error.WriteLineAsync(
                "Set MODERATO_TEST_SERVICEBUS to the emulator's connection string "
                + "(docker compose --profile servicebus up -d).");
            return 2;
        }

        await using var host = new ProductionAdapterHost(serviceBus);
#else
        await using var host = new ProductionAdapterHost();
#endif
        host.UseKestrel(kestrel =>
        {
            kestrel.ListenLocalhost(5180);
            kestrel.ListenLocalhost(7180, listen => listen.UseHttps());
        });
        host.StartServer();

        var stopped = new TaskCompletionSource();
        void Stop(PosixSignalContext context)
        {
            context.Cancel = true;
            stopped.TrySetResult();
        }

        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        var contentRoot = host.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        await Console.Out.WriteLineAsync(
            $"E2eHost: https://localhost:7180 on the production adapters, content root {contentRoot}");
        await stopped.Task;
        return 0;
    }
}
