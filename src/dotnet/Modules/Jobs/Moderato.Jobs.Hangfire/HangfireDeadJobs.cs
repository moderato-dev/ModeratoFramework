using Hangfire.States;
using Moderato.Context;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.Hangfire;

// The dead jobs are Hangfire's failed jobs (an outcome "dead" elects FailedState). Replay and discard run under a
// distributed lock per job and expect the Failed state: the caller that changes the state is the one that handled it.
internal sealed class HangfireDeadJobs(
    HangfireJobsStorage storage
) : IDeadJobs
{
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);
    private static readonly string[] FailedStates = [FailedState.StateName];

    public Task<IReadOnlyList<DeadJobEntry>> ListAsync(int take, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        cancellationToken.ThrowIfCancellationRequested();
        var failed = storage.Storage.GetMonitoringApi().FailedJobs(0, 1000);
        using var connection = storage.Storage.GetConnection();
        var entries = failed
            .Where(j => j.Value.Job is { Args.Count: >= 4 })
            .Select(j => (Id: j.Key, Dto: j.Value))
            .OrderBy(j => j.Dto.FailedAt)
            .Take(take)
            .Select(
                j =>
                {
                    var envelope = Envelope(j.Dto.Job);
                    return new DeadJobEntry(
                        j.Id,
                        envelope.Name,
                        j.Dto.FailedAt is { } at
                            ? new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc))
                            : DateTimeOffset.MinValue,
                        j.Dto.ExceptionMessage ?? j.Dto.Reason ?? string.Empty,
                        connection.GetJobParameter(j.Id, HangfireJobParameters.AttemptName) is { } attempt
                            && int.TryParse(attempt, out var n)
                                ? n
                                : 1,
                        envelope.Name.Split('.', 2)[0],
                        envelope.Context.GetValueOrDefault(ContextHeaders.TenantId));
                })
            .ToList();
        return Task.FromResult<IReadOnlyList<DeadJobEntry>>(entries);
    }

    public Task<DeadJobContent?> GetContentAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = storage.Storage.GetConnection();
        var data = connection.GetJobData(id);
        return Task.FromResult(
            data is { Job.Args.Count: >= 4 }
                && string.Equals(data.State, FailedState.StateName, StringComparison.Ordinal)
                            ? new DeadJobContent(id, Envelope(data.Job).ArgsJson)
                        : null);
    }

    public Task<bool> ReplayAsync(string id, CancellationToken cancellationToken) =>
        ChangeAsync(id, new EnqueuedState(), isRestart: true, cancellationToken);

    public Task<bool> DiscardAsync(string id, CancellationToken cancellationToken) =>
        ChangeAsync(id, new DeletedState { Reason = "Discarded" }, isRestart: false, cancellationToken);

    private Task<bool> ChangeAsync(string id, IState state, bool isRestart, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = storage.Storage.GetConnection();
        using (connection.AcquireDistributedLock("moderato:dead-job:" + id, LockTimeout))
        {
            if (!string.Equals(connection.GetJobData(id)?.State, FailedState.StateName, StringComparison.Ordinal))
            {
                return Task.FromResult(false);
            }

            if (isRestart)
            {
                connection.SetJobParameter(id, HangfireJobParameters.AttemptName, "1");
            }

            var applied = storage.StateChanger.ChangeState(
                new StateChangeContext(storage.Storage, connection, id, state, FailedStates));
            return Task.FromResult(applied?.Name == state.Name);
        }
    }

    private static JobEnvelope Envelope(global::Hangfire.Common.Job job) => HangfireJobArguments.ToEnvelope(
        (string)job.Args[0],
        (string)job.Args[1],
        (string)job.Args[2],
        (string)job.Args[3]);
}
