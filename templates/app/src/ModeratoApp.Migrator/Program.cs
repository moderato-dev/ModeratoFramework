using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ModeratoApp.Migrator;

/// <summary>
/// The deploy step before the new version starts (ADR-0005): any runner that starts a process or a container runs it, with an
/// identity that may run DDL. Logs every applied migration to the console. Exit code 0: every database is up to date; 1: a
/// migration failed or the run was stopped (Ctrl+C, SIGTERM: it stops between modules; each migration is its own transaction).
/// A namespaced entry point: the tests reference this project next to the host and its global <c>Program</c>.
/// </summary>
internal static partial class Program
{
    public static async Task<int> Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        using var host = builder.Build();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger(typeof(Program));
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, keyPress) =>
        {
            keyPress.Cancel = true;
            cancellation.Cancel();
        };
        using var termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, signal =>
        {
            signal.Cancel = true;
            cancellation.Cancel();
        });

        try
        {
            await DatabaseMigrations.RunAsync(builder.Configuration, cancellation.Token, builder.Environment.IsDevelopment(), loggerFactory);
            LogUpToDate(logger);
            return 0;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            LogStopped(logger);
            return 1;
        }
#pragma warning disable CA1031 // The process boundary: any failure is logged and becomes exit code 1 for the runner.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailed(logger, exception);
            return 1;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Every database is up to date")]
    private static partial void LogUpToDate(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stopped before every database was migrated; run the Migrator again")]
    private static partial void LogStopped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Critical, Message = "A migration failed; the databases are at the last applied migration")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
