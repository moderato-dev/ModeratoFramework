using System.Collections.ObjectModel;

namespace Moderato.Jobs.Tests.Fixtures;

/// <summary>An adapter that only records what the runtime hands it.</summary>
public sealed class RecordingBackend : IJobBackend, IRecurringJobBackend
{
    public Collection<EnqueuedJob> Enqueued { get; } = [];

    public Collection<string> Cancelled { get; } = [];

    public Dictionary<string, RecurringJobDefinition> Recurring { get; } = new(StringComparer.Ordinal);

    public Collection<string> Removed { get; } = [];

    public Func<JobEnvelope, bool> IsFailingFor { get; set; } = _ => false;

    public Task<string> EnqueueAsync(
        JobEnvelope envelope,
        DateTimeOffset? runAt,
        string? deduplicationKey,
        CancellationToken cancellationToken)
    {
        if (IsFailingFor(envelope))
        {
            throw new InvalidOperationException("Storage unavailable.");
        }

        Enqueued.Add(new EnqueuedJob(envelope, runAt, deduplicationKey));
        return Task.FromResult($"job-{Enqueued.Count}");
    }

    public Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken)
    {
        Cancelled.Add(jobId);
        return Task.FromResult(true);
    }

    public Task AddOrUpdateAsync(RecurringJobDefinition definition, CancellationToken cancellationToken)
    {
        Recurring[definition.Id] = definition;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string id, CancellationToken cancellationToken)
    {
        Recurring.Remove(id);
        Removed.Add(id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<string>> GetIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyCollection<string>>([.. Recurring.Keys]);
}

public sealed record EnqueuedJob(JobEnvelope Envelope, DateTimeOffset? RunAt, string? DeduplicationKey);
