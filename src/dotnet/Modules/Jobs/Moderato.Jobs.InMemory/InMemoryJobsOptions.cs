namespace Moderato.Jobs.InMemory;

/// <summary>Options of the in-memory adapter.</summary>
public sealed class InMemoryJobsOptions
{
    /// <summary>
    /// Runs a background worker that calls <see cref="InMemoryJobs.RunDueAsync"/> every <see cref="PollInterval"/> on
    /// the registered <c>TimeProvider</c>. On for local runs; off in tests that drive <see cref="InMemoryJobs"/>
    /// themselves.
    /// </summary>
    public bool IsWorkerEnabled { get; set; } = true;

    /// <summary>How often the worker looks for due jobs; more than zero.</summary>
    public TimeSpan PollInterval
    {
        get;
        set =>
            field = value > TimeSpan.Zero
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, "More than zero.");
    } = TimeSpan.FromSeconds(1);
}
