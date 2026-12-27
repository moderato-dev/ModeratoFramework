namespace Moderato.Jobs.Abstractions;

/// <summary>Overloads of <see cref="IJobScheduler"/> without <see cref="JobOptions"/>.</summary>
public static class JobSchedulerExtensions
{
    /// <summary>Runs the job registered for <typeparamref name="TArgs"/> as soon as possible, without
    /// deduplication.</summary>
    /// <returns>The job ID.</returns>
    public static Task<string> EnqueueAsync<TArgs>(
        this IJobScheduler scheduler,
        TArgs args,
        CancellationToken cancellationToken)
        where TArgs : notnull
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        return scheduler.EnqueueAsync(args, JobOptions.Default, cancellationToken);
    }

    /// <summary>Runs the job registered for <typeparamref name="TArgs"/> at <paramref name="runAt"/>, without
    /// deduplication.</summary>
    /// <returns>The job ID.</returns>
    public static Task<string> ScheduleAsync<TArgs>(
        this IJobScheduler scheduler, TArgs args, DateTimeOffset runAt, CancellationToken cancellationToken)
        where TArgs : notnull
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        return scheduler.ScheduleAsync(args, runAt, JobOptions.Default, cancellationToken);
    }
}
