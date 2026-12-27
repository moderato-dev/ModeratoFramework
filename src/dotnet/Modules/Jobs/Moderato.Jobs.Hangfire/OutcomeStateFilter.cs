using Hangfire.States;

namespace Moderato.Jobs.Hangfire;

// The runtime decides retry or dead: Hangfire's own retry never runs.
internal sealed class OutcomeStateFilter(
    TimeProvider time
) : IElectStateFilter
{
    public void OnStateElection(ElectStateContext context)
    {
        if (context.CandidateState is not SucceededState
            || context.CustomData?.TryGetValue(HangfireJobRunner.OutcomeItem, out var item) != true
            || item is not JobAttemptOutcome outcome)
        {
            return;
        }

        var attempt = HangfireJobParameters.Attempt(context);
        if (JobOutcomeStates.Elect(outcome, attempt, time.GetUtcNow()) is not var (state, nextAttempt))
        {
            return;
        }

        if (nextAttempt != attempt)
        {
            context.SetJobParameter(HangfireJobParameters.AttemptName, nextAttempt);
        }

        context.CandidateState = state;
    }
}
