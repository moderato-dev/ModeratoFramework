using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Hosting;

namespace E2eHost;

/// <summary>The entry point; not top-level statements, whose generated <c>Program</c> would hide the host's.</summary>
internal static class Entry
{
    /// <summary>
    /// Serves the host on its production adapters until SIGINT or SIGTERM (<c>scripts/e2e/run.mjs --full</c> stops it).
    /// </summary>
    /// <returns>0 when stopped, 2 when a setting is missing.</returns>
    public static async Task<int> Main()
    {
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
        await Console.Out.WriteLineAsync("E2eHost: https://localhost:7180 on the production adapters.");
        await stopped.Task;
        return 0;
    }
}
