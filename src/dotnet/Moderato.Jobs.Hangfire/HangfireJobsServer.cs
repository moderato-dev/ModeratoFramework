using System.Diagnostics.CodeAnalysis;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// The host's Hangfire server (workers, Hangfire's delayed-job scheduler) and the adapter's recurring scheduler,
/// polling on the registered <see cref="TimeProvider"/>. Stopping: no new attempts start; running ones get
/// <see cref="HangfireJobsOptions.StopTimeout"/>, then their token is cancelled (interrupted, requeued); the wait ends
/// with the host's stop token. Can be started again.
/// </summary>
internal sealed partial class HangfireJobsServer(
    HangfireJobsStorage storage,
    HangfireJobsOptions options,
    HangfireRecurringScheduler recurring,
    IServiceProvider services,
    TimeProvider time,
    ILogger<HangfireJobsServer> logger
) : IHostedService,
    IDisposable
{
    private BackgroundJobServer? _server;
    private CancellationTokenSource? _stopping;
    private Task? _recurringLoop;
    private IDisposable? _logging;
    private readonly Lock _gate = new();

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (services.GetService<ILoggerFactory>() is { } loggerFactory)
        {
            // Hangfire logs through a process-wide provider: forward to this host while it runs.
            _logging ??= HangfireLogForwarder.Instance.Attach(loggerFactory);
        }

        var serverOptions = new BackgroundJobServerOptions
        {
            Queues = [.. options.ServerQueues],
            SchedulePollingInterval = options.SchedulePollingInterval,
            StopTimeout = options.StopTimeout,
            Activator = new ServiceProviderJobActivator(services),
            FilterProvider = storage.Filters,
        };
        if (options.WorkerCount is { } workers)
        {
            serverOptions.WorkerCount = workers;
        }

        var stopping = new CancellationTokenSource();
        lock (_gate)
        {
            _server = new BackgroundJobServer(serverOptions, storage.Storage);
            _stopping = stopping;
            _recurringLoop = RunRecurringAsync(stopping.Token);
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // Idempotent: one caller takes the running parts over, so stopping again, concurrently or after Dispose is a
        // no-op.
        CancellationTokenSource? stopping;
        Task? loop;
        BackgroundJobServer? server;
        lock (_gate)
        {
            (stopping, loop, server) = (_stopping, _recurringLoop, _server);
            (_stopping, _recurringLoop, _server) = (null, null, null);
        }

        if (stopping is not null)
        {
            await stopping.CancelAsync().ConfigureAwait(false);
            await (loop ?? Task.CompletedTask).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            stopping.Dispose();
        }

        if (server is null)
        {
            return;
        }

        server.SendStop();
        try
        {
            await server.WaitForShutdownAsync(cancellationToken).ConfigureAwait(false);
            server.Dispose();
            lock (_gate)
            {
                _logging?.Dispose();
                _logging = null;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The host's stop timeout is over: leave the workers to Hangfire's shutdown timeout; Dispose releases the
            // server.
            lock (_gate)
            {
#pragma warning disable CA1508 // False positive: another StartAsync may have set _server since this call took it.
                _server ??= server;
#pragma warning restore CA1508
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _stopping?.Dispose();
            _stopping = null;
            _server?.Dispose();
            _server = null;
            _logging?.Dispose();
            _logging = null;
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A failing pass (storage down) must not stop the loop; it is logged and the next poll tries "
            + "again.")]
    private async Task RunRecurringAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();   // StartAsync returns at once; the first pass runs in the background
        using var timer = new PeriodicTimer(options.SchedulePollingInterval, time);
        do
        {
            try
            {
                await recurring.TriggerDueAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                RecurringPassFailed(logger, exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(
        EventId = 202,
        Level = LogLevel.Error,
        Message = "Triggering the due recurring jobs failed; the next poll tries again")]
    private static partial void RecurringPassFailed(ILogger logger, Exception exception);

    /// <summary>
    /// Activates <see cref="HangfireJobRunner"/> from this host's services, never from Hangfire's static activator.
    /// </summary>
    private sealed class ServiceProviderJobActivator(
        IServiceProvider services
    ) : JobActivator
    {
        public override object ActivateJob(Type jobType) => services.GetRequiredService(jobType);
    }
}
