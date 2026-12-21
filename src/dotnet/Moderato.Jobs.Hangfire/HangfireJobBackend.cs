using System.Globalization;
using Hangfire.States;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// The adapter's ports on Hangfire storage. A Moderato job is one Hangfire background job: its ID is the Moderato job
/// ID and stays the same over all attempts (a retry reschedules the same background job). Deduplication keys and
/// recurring jobs are hashes and sets in the same storage, changed under Hangfire distributed locks, so several servers
/// can share it. Hangfire's storage API is synchronous: the tasks complete when the storage call returns.
/// </summary>
internal sealed class HangfireJobBackend(
    HangfireJobsStorage storage,
    TimeProvider time
) : IJobBackend,
    IRecurringJobBackend
{
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);

    private static readonly string[] PendingStates = [
        EnqueuedState.StateName,
        ScheduledState.StateName,
        ProcessingState.StateName,
        AwaitingState.StateName
    ];

    private static readonly string[] CancellableStates = [
        EnqueuedState.StateName,
        ScheduledState.StateName,
        AwaitingState.StateName
    ];

    public Task<string> EnqueueAsync(
        JobEnvelope envelope,
        DateTimeOffset? runAt,
        string? deduplicationKey,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        cancellationToken.ThrowIfCancellationRequested();
        var job = HangfireJobArguments.ToJob(envelope, storage.Queue);
        IState state = runAt is { } at ? new ScheduledState(HangfireSchedule.NotBefore(at)) : new EnqueuedState();
        if (deduplicationKey is null)
        {
            return Task.FromResult(storage.Client.Create(job, state, parameters: null));
        }

        var hash = HangfireStorageKeys.Deduplication(deduplicationKey);
        using var connection = storage.Storage.GetConnection();
        using (connection.AcquireDistributedLock(hash, LockTimeout))
        {
            // A key whose job is no longer pending (a missed state change, a job removed by hand) is stale: replace it.
            if (HangfireStorageKeys.JobIdOf(connection.GetAllEntriesFromHash(hash)) is { } existing
                && connection.GetJobData(existing)?.State is { } current
                && PendingStates.Contains(current, StringComparer.OrdinalIgnoreCase))
            {
                return Task.FromResult(existing);
            }

            var jobId = storage.Client.Create(
                job,
                state,
                new Dictionary<string, object> { [HangfireJobParameters.DeduplicationKeyName] = deduplicationKey });
            using var transaction = connection.CreateWriteTransaction();
            transaction.SetRangeInHash(
                hash,
                [new(HangfireStorageKeys.JobIdField, jobId), new(HangfireStorageKeys.KeyField, deduplicationKey)]);
            transaction.Commit();
            return Task.FromResult(jobId);
        }
    }

    public Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(jobId);
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = storage.Storage.GetConnection();

        // Under Hangfire's job lock: a worker that already fetched it cannot move it to processing any more.
        var applied = storage.StateChanger.ChangeState(new StateChangeContext(
            storage.Storage, connection, jobId, new DeletedState { Reason = "Cancelled" }, CancellableStates));
        return Task.FromResult(applied?.Name == DeletedState.StateName);
    }

    public Task AddOrUpdateAsync(RecurringJobDefinition definition, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Id.Length > HangfireStorageKeys.MaxRecurringIdLength)
        {
            throw new ArgumentException(
                $"Recurring ID '{definition.Id}' is longer than {HangfireStorageKeys.MaxRecurringIdLength} characters, "
                + "the most a Hangfire key can hold.",
                nameof(definition));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var hash = HangfireStorageKeys.Recurring(definition.Id);
        using var connection = storage.Storage.GetConnection();
        using (connection.AcquireDistributedLock(HangfireStorageKeys.RecurringLock, LockTimeout))
        {
            var stored = StoredRecurringJob.From(connection.GetAllEntriesFromHash(hash));
            var nextRunAt = stored is not null && stored.Definition.Cron == definition.Cron
                && stored.Definition.TimeZoneId == definition.TimeZoneId
                ? stored.NextRunAt
                : definition.GetNextOccurrence(time.GetUtcNow());
            using var transaction = connection.CreateWriteTransaction();
            transaction.SetRangeInHash(hash, new StoredRecurringJob(definition, nextRunAt).ToHash());
            transaction.AddToSet(HangfireStorageKeys.RecurringSet, definition.Id, HangfireStorageKeys.Score(nextRunAt));
            transaction.Commit();
        }

        return Task.CompletedTask;
    }

    public Task RemoveAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = storage.Storage.GetConnection();
        using (connection.AcquireDistributedLock(HangfireStorageKeys.RecurringLock, LockTimeout))
        {
            using var transaction = connection.CreateWriteTransaction();
            transaction.RemoveHash(HangfireStorageKeys.Recurring(id));
            transaction.RemoveFromSet(HangfireStorageKeys.RecurringSet, id);
            transaction.Commit();
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<string>> GetIdsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = storage.Storage.GetConnection();
        return Task.FromResult<IReadOnlyCollection<string>>(
            connection.GetAllItemsFromSet(HangfireStorageKeys.RecurringSet));
    }
}

/// <summary>A recurring job as the hash <c>moderato:recurring:&lt;id&gt;</c> holds it.</summary>
internal sealed record StoredRecurringJob(RecurringJobDefinition Definition, DateTimeOffset NextRunAt)
{
    public static StoredRecurringJob? From(Dictionary<string, string>? hash)
    {
        if (hash is null
            || !hash.TryGetValue(nameof(RecurringJobDefinition.Id), out var id)
            || !hash.TryGetValue(nameof(RecurringJobDefinition.JobName), out var jobName)
            || !hash.TryGetValue(nameof(RecurringJobDefinition.ArgsJson), out var argsJson)
            || !hash.TryGetValue(nameof(RecurringJobDefinition.Cron), out var cron)
            || !hash.TryGetValue(nameof(RecurringJobDefinition.TimeZoneId), out var timeZoneId)
            || !hash.TryGetValue(nameof(RecurringJobDefinition.Scope), out var scope)
            || !hash.TryGetValue(nameof(NextRunAt), out var nextRunAt))
        {
            return null;
        }

        return new StoredRecurringJob(
            new RecurringJobDefinition(id, jobName, argsJson, cron, timeZoneId, Enum.Parse<RecurringScope>(scope)),
            DateTimeOffset.ParseExact(nextRunAt, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
    }

    public KeyValuePair<string, string>[] ToHash() =>
    [
        new(nameof(RecurringJobDefinition.Id), Definition.Id),
        new(nameof(RecurringJobDefinition.JobName), Definition.JobName),
        new(nameof(RecurringJobDefinition.ArgsJson), Definition.ArgsJson),
        new(nameof(RecurringJobDefinition.Cron), Definition.Cron),
        new(nameof(RecurringJobDefinition.TimeZoneId), Definition.TimeZoneId),
        new(nameof(RecurringJobDefinition.Scope), Definition.Scope.ToString()),
        new(nameof(NextRunAt), NextRunAt.ToString("O", CultureInfo.InvariantCulture)),
    ];
}
