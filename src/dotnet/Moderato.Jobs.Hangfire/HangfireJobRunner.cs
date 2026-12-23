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

    /// <summary>Runs one attempt of a Moderato job; Hangfire calls it. Retry or dead: returns and leaves the outcome
    /// for the adapter's state filter. Interrupted by shutdown: throws, so Hangfire requeues the same
    /// attempt.</summary>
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
