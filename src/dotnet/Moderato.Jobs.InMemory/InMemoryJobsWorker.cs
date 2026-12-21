using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Moderato.Jobs.InMemory;

/// <summary>Runs due jobs every poll interval on the registered <see cref="TimeProvider"/> (local runs).</summary>
internal sealed partial class InMemoryJobsWorker(
    InMemoryJobs jobs,
    InMemoryJobsOptions options,
    TimeProvider time,
    ILogger logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.PollInterval, time);
        try
        {
            do
            {
                await RunDueAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutdown: interrupted jobs are lost with the process (in-memory).
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One failing run (e.g. the tenant catalog) must not stop the worker; it is logged.")]
    private async Task RunDueAsync(CancellationToken stoppingToken)
    {
        try
        {
            await jobs.RunDueAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            RunFailed(logger, exception);
        }
    }

    [LoggerMessage(
        EventId = 101,
        Level = LogLevel.Error,
        Message = "The in-memory job worker failed to run due jobs; it tries again at the next poll")]
    private static partial void RunFailed(ILogger logger, Exception exception);
}
