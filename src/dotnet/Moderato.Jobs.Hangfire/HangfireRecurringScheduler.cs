using System.Diagnostics.CodeAnalysis;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;

namespace Moderato.Jobs.Hangfire;

// Not Hangfire's recurring jobs: they run some schedules twice in an autumn DST overlap, and their misfire modes report
// the wrong occurrence or run every missed one.
internal sealed partial class HangfireRecurringScheduler(
    HangfireJobsStorage storage,
    IJobExecutor executor,
    TimeProvider time,
    ILogger<HangfireRecurringScheduler> logger
)
{
    private const int BatchSize = 1000;

    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One failing recurring job must not stop the others; it is logged and triggers again at the "
            + "next pass.")]
    public async Task<int> TriggerDueAsync(CancellationToken cancellationToken)
    {
        using var connection = (JobStorageConnection)storage.Storage.GetConnection();
        using var gate = connection.AcquireDistributedLock(HangfireStorageKeys.RecurringLock, LockTimeout);
        var now = time.GetUtcNow();
        var triggered = 0;
        foreach (var id in connection.GetFirstByLowestScoreFromSet(
            HangfireStorageKeys.RecurringSet,
            0,
            HangfireStorageKeys.Score(now),
            BatchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stored = StoredRecurringJob.From(connection.GetAllEntriesFromHash(HangfireStorageKeys.Recurring(id)));
            if (stored is null)
            {
                Remove(connection, id);
                continue;
            }

            if (stored.NextRunAt > now)
            {
                continue;
            }

            try
            {
                // Trigger before moving on: a crash in between triggers again (the deduplication key absorbs it), never
                // loses it.
                await executor.TriggerRecurringAsync(
                    stored.Definition,
                    stored.NextRunAt,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                OccurrenceFailed(logger, exception, id);
                continue;
            }

            var next = stored.Definition.GetNextOccurrence(now);
            using var transaction = connection.CreateWriteTransaction();
            transaction.SetRangeInHash(HangfireStorageKeys.Recurring(id), (stored with { NextRunAt = next }).ToHash());
            transaction.AddToSet(HangfireStorageKeys.RecurringSet, id, HangfireStorageKeys.Score(next));
            transaction.Commit();
            triggered++;
        }

        return triggered;
    }

    private static void Remove(JobStorageConnection connection, string id)
    {
        using var transaction = connection.CreateWriteTransaction();
        transaction.RemoveFromSet(HangfireStorageKeys.RecurringSet, id);
        transaction.Commit();
    }

    [LoggerMessage(
        EventId = 201,
        Level = LogLevel.Error,
        Message = "Triggering an occurrence of recurring job {RecurringId} failed; it is triggered again at the next "
            + "pass")]
    private static partial void OccurrenceFailed(ILogger logger, Exception exception, string recurringId);
}
