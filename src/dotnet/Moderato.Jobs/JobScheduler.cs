using Moderato.Context;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>
/// Turns typed arguments into an envelope with the scheduling scope's context and hands it to the adapter.
/// </summary>
internal sealed class JobScheduler(
    JobRegistry registry,
    JobSerializer serializer,
    IContextPropagator propagator,
    IJobBackend backend,
    TimeProvider time
) : IJobScheduler
{
    public Task<string> EnqueueAsync<TArgs>(TArgs args, JobOptions options, CancellationToken cancellationToken)
        where TArgs : notnull =>
        SubmitAsync(args, runAt: null, options, cancellationToken);

    public Task<string> ScheduleAsync<TArgs>(
        TArgs args,
        DateTimeOffset runAt,
        JobOptions options,
        CancellationToken cancellationToken)
        where TArgs : notnull =>
        SubmitAsync(args, runAt, options, cancellationToken);

    public Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(jobId);
        return backend.CancelAsync(jobId, cancellationToken);
    }

    private Task<string> SubmitAsync<TArgs>(
        TArgs args,
        DateTimeOffset? runAt,
        JobOptions options,
        CancellationToken cancellationToken)
        where TArgs : notnull
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(options);

        var registration = registry.GetByArgs(typeof(TArgs));
        var context = propagator.Capture();
        var now = time.GetUtcNow();
        var later = runAt > now ? runAt : null;
        var envelope = new JobEnvelope(registration.Name, serializer.Serialize(args), context, later ?? now);
        var key = options.DeduplicationKey is { } k ? DeduplicationKeys.For(context, registration.Name, k) : null;
        return backend.EnqueueAsync(envelope, later, key, cancellationToken);
    }
}
