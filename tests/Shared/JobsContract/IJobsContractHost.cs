namespace Moderato.Jobs.Contract;

/// <summary>
/// A started host with the job runtime and one adapter, as the contract tests drive it. A fake-time adapter moves its
/// clock; a real-time adapter (Hangfire) waits: the tests only let seconds to minutes pass.
/// </summary>
public interface IJobsContractHost : IAsyncDisposable
{
    /// <summary>The host's root services.</summary>
    IServiceProvider Services { get; }

    /// <summary>The adapter's current time.</summary>
    DateTimeOffset Now { get; }

    /// <summary>Returns when every job that is due now, and every job those make due now, has finished.</summary>
    /// <returns>A task.</returns>
    Task RunDueJobsAsync();

    /// <summary>
    /// Lets <paramref name="duration"/> pass while the host runs: every job and occurrence that falls due meanwhile
    /// runs, at its time. Returns when those have finished; does not wait for jobs another call started.
    /// </summary>
    /// <param name="duration">How long.</param>
    /// <returns>A task.</returns>
    Task AdvanceAsync(TimeSpan duration);

    /// <summary>Lets <paramref name="duration"/> pass while the host is down: nothing runs meanwhile.</summary>
    /// <param name="duration">How long.</param>
    /// <returns>A task.</returns>
    Task SimulateDowntimeAsync(TimeSpan duration);

    /// <summary>Whether the adapter keeps the job as dead (failed, never runs again).</summary>
    /// <param name="jobId">The job ID.</param>
    /// <returns><see langword="true"/> when dead.</returns>
    Task<bool> IsDeadAsync(string jobId);
}
