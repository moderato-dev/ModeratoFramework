using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Hangfire.States;

namespace Moderato.Jobs.Hangfire;

/// <summary>The Hangfire state that carries out an outcome of <see cref="IJobExecutor.ExecuteAsync"/>.</summary>
internal static class JobOutcomeStates
{
    /// <summary>
    /// Retry: scheduled at <paramref name="now"/> + delay, next attempt + 1. Dead: failed with the error, attempt kept.
    /// Succeeded: <see langword="null"/> (Hangfire's succeeded state stays).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An interrupted attempt (requeued by Hangfire, never elected) or no
    /// outcome.</exception>
    public static (IState State, int NextAttempt)? Elect(JobAttemptOutcome outcome, int attempt, DateTimeOffset now) =>
        outcome.Kind switch
        {
            JobAttemptOutcomeKind.Succeeded => null,
            JobAttemptOutcomeKind.Retry => (
                new ScheduledState(HangfireSchedule.NotBefore(now + outcome.RetryAfter))
                {
                    Reason = string.Create(
                        CultureInfo.InvariantCulture,
                        $"Attempt {attempt} failed, retrying: {outcome.Error}"),
                },
                attempt + 1),
            JobAttemptOutcomeKind.Dead => (
                new FailedState(new DeadJobException(outcome.Error ?? "Unknown error."))
                {
                    Reason = string.Create(CultureInfo.InvariantCulture, $"Dead after attempt {attempt}"),
                },
                attempt),
            _ => throw new ArgumentOutOfRangeException(
                nameof(outcome),
                outcome,
                "Only succeeded, retry and dead outcomes elect a state."),
        };
}

/// <summary>The error of a dead job, as Hangfire's failed state shows it. Never thrown.</summary>
/// <param name="message">The error from the outcome.</param>
[SuppressMessage(
    "Design",
    "CA1064:Exceptions should be public",
    Justification = "Never thrown or caught: Hangfire stores only its type name and message in the failed state.")]
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Created from an outcome's error only.")]
internal sealed class DeadJobException(
    string message
) : Exception(message);
