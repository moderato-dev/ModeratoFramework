using Hangfire.States;
using Hangfire.Storage;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// Frees a job's deduplication key when the job leaves the pending states (succeeded, failed = dead, deleted =
/// cancelled), in the same transaction as the state change. Only when the key still points at this job.
/// </summary>
internal sealed class DeduplicationStateFilter : IApplyStateFilter
{
    private static readonly string[] FinishedStates = [
        SucceededState.StateName,
        FailedState.StateName,
        DeletedState.StateName
    ];

    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        if (!FinishedStates.Contains(context.NewState.Name, StringComparer.OrdinalIgnoreCase)
            || context.GetJobParameter<string>(
                HangfireJobParameters.DeduplicationKeyName,
                allowStale: true) is not { } key)
        {
            return;
        }

        var hash = HangfireStorageKeys.Deduplication(key);
        if (HangfireStorageKeys.JobIdOf(context.Connection.GetAllEntriesFromHash(hash)) == context.BackgroundJob.Id)
        {
            transaction.RemoveHash(hash);
        }
    }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
    }
}
