using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Hangfire.States;

namespace Moderato.Jobs.Hangfire;

internal static class JobOutcomeStates
{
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
            JobAttemptOutcomeKind.Postponed => (
                new ScheduledState(HangfireSchedule.NotBefore(now + outcome.RetryAfter))
                {
                    Reason = "Waits: the tenant is suspended",
                },
                attempt),
            JobAttemptOutcomeKind.Dead => (
                new FailedState(new DeadJobException(outcome.Error ?? "Unknown error."))
                {
                    Reason = string.Create(CultureInfo.InvariantCulture, $"Dead after attempt {attempt}"),
                },
                attempt),
            _ => throw new ArgumentOutOfRangeException(
                nameof(outcome),
                outcome,
                "Only succeeded, retry, postponed and dead outcomes elect a state."),
        };
}

// Never thrown: the error of a dead job, as Hangfire's failed state shows it.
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
