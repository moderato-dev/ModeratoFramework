using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Files.EntityFrameworkCore;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class FileScanService(
    FileScans scans,
    FileScanSignal signal,
    IOptions<FileUploadOptions> options,
    TimeProvider time,
    ILogger<FileScanService> logger
) : BackgroundService
{
    private const int MaxConcurrentScans = 4;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The build starts the host only to write the OpenAPI document: no settings, no database.
        if (Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider" || !options.Value.IsScanningEnabled)
            return;

        var running = new List<Task>();
        try
        {
            while (true)
            {
                foreach (var module in scans.Modules)
                {
                    running.RemoveAll(scan => scan.IsCompleted);
                    if (running.Count < MaxConcurrentScans)
                        await StartDueAsync(module, running, stoppingToken).ConfigureAwait(false);
                }

                await signal.WaitAsync(PollInterval, time, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (stoppingToken.IsCancellationRequested
            && exception is OperationCanceledException or DbException)
        {
            await Task.WhenAll(running).ConfigureAwait(false);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "The loop survives a database that is down.")]
    private async Task StartDueAsync(string module, List<Task> running, CancellationToken cancellationToken)
    {
        try
        {
            var due = await scans.ClaimAsync(module, MaxConcurrentScans - running.Count, cancellationToken)
                .ConfigureAwait(false);
            running.AddRange(due.Select(scan => ScanAsync(scan, cancellationToken)));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogClaimFailed(logger, exception, module);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "The file stays claimed for a while and is tried again.")]
    private async Task ScanAsync(DueScan scan, CancellationToken cancellationToken)
    {
        try
        {
            await scans.ScanAsync(scan, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (!cancellationToken.IsCancellationRequested)
                LogScanStopped(logger, exception, scan.FileId);
        }
        finally
        {
            // There is room for the next one.
            signal.Notify();
        }
    }

    [LoggerMessage(LogLevel.Error, "The files of module {Module} that wait for a scan cannot be read.")]
    private static partial void LogClaimFailed(ILogger logger, Exception exception, string module);

    [LoggerMessage(LogLevel.Error, "The scan of file {FileId} stopped; it is tried again.")]
    private static partial void LogScanStopped(ILogger logger, Exception exception, Guid fileId);
}
