using System.ComponentModel;
using Hangfire;
using Hangfire.Server;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// Hangfire's only entry point into Moderato jobs: every Moderato job is a Hangfire background job calling
/// <see cref="RunAsync"/> with strings. Not for application code; jobs are scheduled with <c>IJobScheduler</c>.
/// </summary>
/// <param name="executor">The job runtime.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class HangfireJobRunner(
    IJobExecutor executor
)
{
    internal const string OutcomeItem = "Moderato.Outcome";

    /// <summary>
    /// Runs one attempt of a Moderato job. Succeeded: returns. Retry or dead: returns too and leaves the outcome for
    /// the adapter's state filter, which schedules the next attempt or fails the job (Hangfire's own retry is off).
    /// Interrupted by shutdown: throws, so Hangfire requeues the job and the attempt runs again with the same number.
    /// </summary>
    /// <param name="name">The job name; the dashboard's display name.</param>
    /// <param name="argsJson">The arguments as JSON.</param>
    /// <param name="context">The captured context headers as JSON.</param>
    /// <param name="scheduledFor">When the job was due, ISO 8601 round-trip format.</param>
    /// <param name="performContext">Supplied by Hangfire: the background job (its ID is the Moderato job ID) and its
    /// parameters.</param>
    /// <param name="cancellationToken">Supplied by Hangfire: cancelled when the server shuts down.</param>
    /// <returns>A task that completes when the attempt is over.</returns>
    [JobDisplayName("{0}")]
    [AutomaticRetry(Attempts = 0, LogEvents = false)]
    public async Task RunAsync(
        string name,
        string argsJson,
        string context,
        string scheduledFor,
        PerformContext? performContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(performContext);
        var envelope = HangfireJobArguments.ToEnvelope(name, argsJson, context, scheduledFor);
        var attempt = HangfireJobParameters.Attempt(performContext);
        var outcome = await executor.ExecuteAsync(
            envelope,
            performContext.BackgroundJob.Id,
            attempt,
            cancellationToken).ConfigureAwait(false);
        if (outcome.Kind == JobAttemptOutcomeKind.Interrupted)
        {
            // Hangfire requeues a job whose attempt ends with the shutdown token's cancellation; its state stays
            // Processing.
            cancellationToken.ThrowIfCancellationRequested();
            throw new OperationCanceledException("The attempt was interrupted.");
        }

        if (outcome.Kind != JobAttemptOutcomeKind.Succeeded)
        {
            performContext.Items[OutcomeItem] = outcome;
        }
    }
}
