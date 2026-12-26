using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.InMemory;

/// <summary>
/// The in-memory job adapter: a complete, NON-DURABLE adapter driven by the registered <see cref="TimeProvider"/>.
/// Pending jobs, dead jobs and recurring state live in this process only and are lost on restart. For tests ("flow
/// tests" without infrastructure, with <c>FakeTimeProvider</c>) and local runs; never for production.
/// </summary>
public sealed class InMemoryJobs : IJobBackend,
    IRecurringJobBackend,
    IDeadJobs
{
    private readonly Lock _gate = new();
    private readonly TimeProvider _time;
    private readonly IServiceProvider _services;
    private readonly Dictionary<string, PendingJob> _pending = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _jobIdsByKey = new(StringComparer.Ordinal);
    private readonly List<DeadJob> _dead = [];
    private readonly Dictionary<string, RecurringState> _recurring = new(StringComparer.Ordinal);
    private long _lastId;

    internal InMemoryJobs(TimeProvider time, IServiceProvider services)
    {
        _time = time;
        _services = services;
    }

    /// <summary>
    /// Pending jobs (scheduled, enqueued, running, waiting for a retry), in the order they become due.
    /// </summary>
    public IReadOnlyList<ScheduledJob> Scheduled
    {
        get
        {
            lock (_gate)
            {
                return [
                    .. _pending.Values.OrderBy(j => j.DueAt).ThenBy(j => j.Sequence).Select(j => j.ToScheduledJob())
                ];
            }
        }
    }

    /// <summary>Jobs that will never run again, oldest first.</summary>
    public IReadOnlyList<DeadJob> Dead
    {
        get
        {
            lock (_gate)
            {
                return [.. _dead];
            }
        }
    }

    /// <summary>The recurring jobs, by ID.</summary>
    public IReadOnlyList<RecurringJobDefinition> Recurring
    {
        get
        {
            lock (_gate)
            {
                return [.. _recurring.Values.Select(r => r.Definition).OrderBy(d => d.Id, StringComparer.Ordinal)];
            }
        }
    }

    /// <summary>
    /// When the next job that is not running, or the next recurring occurrence, is due; <see langword="null"/> when
    /// nothing is.
    /// </summary>
    public DateTimeOffset? NextDueAt
    {
        get
        {
            lock (_gate)
            {
                return _pending.Values.Where(j => !j.IsRunning).Select(j => (DateTimeOffset?)j.DueAt)
                    .Concat(_recurring.Values.Select(r => (DateTimeOffset?)r.NextRunAt))
                    .Min();
            }
        }
    }

    // Resolved on first use: the executor depends on this adapter.
    private IJobExecutor Executor => field ??= _services.GetRequiredService<IJobExecutor>();

    /// <summary>Runs everything that is due now: recurring occurrences (once each, however many were missed), then the
    /// due jobs, side by side; repeats until nothing is due, so jobs made due by those run too. Returns when the jobs
    /// it started finished; jobs another call started are not waited for and never run twice at once.</summary>
    /// <returns>The number of attempts run.</returns>
    public async Task<int> RunDueAsync(CancellationToken cancellationToken = default)
    {
        var attempts = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var (definition, occurrence) in TakeDueOccurrences())
            {
                await Executor.TriggerRecurringAsync(definition, occurrence, cancellationToken);
            }

            var due = TakeDueJobs();
            if (due.Count == 0)
            {
                return attempts;
            }

            await Task.WhenAll(due.Select(job => RunAsync(job, cancellationToken)));
            attempts += due.Count;
        }
    }

    /// <summary>Lets <paramref name="duration"/> pass on a fake clock: moves the clock to each due time in turn (with
    /// <paramref name="advanceClock"/>, e.g. <c>FakeTimeProvider.Advance</c>) and runs what is due there, then to the
    /// end. Retries and recurring occurrences inside the period run at their time.</summary>
    public async Task AdvanceAsync(
        TimeSpan duration,
        Action<TimeSpan> advanceClock,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(advanceClock);

        var target = _time.GetUtcNow() + duration;
        await RunDueAsync(cancellationToken);
        while (NextDueAt is { } due && due <= target)
        {
            MoveClockTo(due, advanceClock);
            await RunDueAsync(cancellationToken);
        }

        MoveClockTo(target, advanceClock);
        await RunDueAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<string> EnqueueAsync(
        JobEnvelope envelope,
        DateTimeOffset? runAt,
        string? deduplicationKey,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        lock (_gate)
        {
            if (deduplicationKey is not null && _jobIdsByKey.TryGetValue(deduplicationKey, out var pending))
            {
                return Task.FromResult(pending);
            }

            var sequence = ++_lastId;
            var id = $"job-{sequence}";
            _pending[id] = new PendingJob(id, envelope, runAt ?? _time.GetUtcNow(), deduplicationKey, sequence);
            if (deduplicationKey is not null)
            {
                _jobIdsByKey[deduplicationKey] = id;
            }

            return Task.FromResult(id);
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<DeadJobEntry>> ListAsync(int take, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<DeadJobEntry>>(
                [
                    .. _dead
                        .OrderBy(job => job.DiedAt)
                        .Take(take)
                        .Select(
                            job => new DeadJobEntry(
                                job.Id,
                                job.Name,
                                job.DiedAt,
                                job.Error,
                                job.Attempts,
                                job.Name.Split('.', 2)[0],
                                job.Envelope.Context.GetValueOrDefault(ContextHeaders.TenantId)))
                ]);
        }
    }

    /// <inheritdoc/>
    public Task<DeadJobContent?> GetContentAsync(string id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(
                _dead.Find(job => job.Id == id) is { } dead ? new DeadJobContent(id, dead.Envelope.ArgsJson) : null);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The job is queued again with its stored context, so it runs in its own tenant.</remarks>
    public Task<bool> ReplayAsync(string id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_dead.Find(job => job.Id == id) is not { } dead)
            {
                return Task.FromResult(false);
            }

            _dead.Remove(dead);
            var sequence = ++_lastId;
            var newId = $"job-{sequence}";
            _pending[newId] = new PendingJob(newId, dead.Envelope, _time.GetUtcNow(), null, sequence);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task<bool> DiscardAsync(string id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_dead.RemoveAll(job => job.Id == id) > 0);
        }
    }

    /// <inheritdoc/>
    public Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(jobId, out var job) || job.IsRunning)
            {
                return Task.FromResult(false);
            }

            Forget(job);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task AddOrUpdateAsync(RecurringJobDefinition definition, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        lock (_gate)
        {
            if (_recurring.TryGetValue(definition.Id, out var existing)
                && existing.Definition.Cron == definition.Cron
                && existing.Definition.TimeZoneId == definition.TimeZoneId)
            {
                existing.Definition = definition;
            }
            else
            {
                _recurring[definition.Id] = new RecurringState(
                    definition,
                    definition.GetNextOccurrence(_time.GetUtcNow()));
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveAsync(string id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _recurring.Remove(id);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyCollection<string>> GetIdsAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyCollection<string>>([.. _recurring.Keys]);
        }
    }

    private List<(RecurringJobDefinition Definition, DateTimeOffset Occurrence)> TakeDueOccurrences()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var due = new List<(RecurringJobDefinition, DateTimeOffset)>();
            foreach (var state in _recurring.Values.Where(r => r.NextRunAt <= now).OrderBy(r => r.NextRunAt))
            {
                // Misfire: one occurrence for all the missed ones; the next one is computed from now.
                due.Add((state.Definition, state.NextRunAt));
                state.NextRunAt = state.Definition.GetNextOccurrence(now);
            }

            return due;
        }
    }

    private List<PendingJob> TakeDueJobs()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var due = _pending.Values.Where(j => !j.IsRunning && j.DueAt <= now).OrderBy(j => j.DueAt).ThenBy(
                j => j.Sequence).ToList();
            due.ForEach(j => j.IsRunning = true);
            return due;
        }
    }

    private async Task RunAsync(PendingJob job, CancellationToken cancellationToken)
    {
        JobAttemptOutcome outcome;
        try
        {
            outcome = await Executor.ExecuteAsync(job.Envelope, job.Id, job.Attempt, cancellationToken);
        }
        catch
        {
            lock (_gate)
            {
                job.IsRunning = false;
            }

            throw;
        }

        lock (_gate)
        {
            job.IsRunning = false;
            switch (outcome.Kind)
            {
                case JobAttemptOutcomeKind.Succeeded:
                    Forget(job);
                    break;
                case JobAttemptOutcomeKind.Retry:
                    job.Attempt++;
                    job.DueAt = _time.GetUtcNow() + outcome.RetryAfter;
                    job.LastError = outcome.Error;
                    break;
                case JobAttemptOutcomeKind.Dead:
                    Forget(job);
                    _dead.Add(
                        new DeadJob(
                            job.Id,
                            job.Envelope,
                            job.Attempt,
                            outcome.Error ?? "Unknown error.",
                            _time.GetUtcNow()));
                    break;
                case JobAttemptOutcomeKind.Interrupted:
                    break;
                case JobAttemptOutcomeKind.Postponed:
                    job.DueAt = _time.GetUtcNow() + outcome.RetryAfter;
                    break;
                case JobAttemptOutcomeKind.None:
                default:
                    throw new InvalidOperationException($"Unexpected job outcome {outcome}.");
            }
        }
    }

    private void Forget(PendingJob job)
    {
        _pending.Remove(job.Id);
        if (job.DeduplicationKey is { } key)
        {
            _jobIdsByKey.Remove(key);
        }
    }

    private void MoveClockTo(DateTimeOffset target, Action<TimeSpan> advanceClock)
    {
        var step = target - _time.GetUtcNow();
        if (step > TimeSpan.Zero)
        {
            advanceClock(step);
        }
    }

    private sealed class PendingJob(
        string id,
        JobEnvelope envelope,
        DateTimeOffset dueAt,
        string? deduplicationKey,
        long sequence
    )
    {
        public string Id { get; } = id;

        public JobEnvelope Envelope { get; } = envelope;

        public string? DeduplicationKey { get; } = deduplicationKey;

        public long Sequence { get; } = sequence;

        public DateTimeOffset DueAt { get; set; } = dueAt;

        public int Attempt { get; set; } = 1;

        public bool IsRunning { get; set; }

        public string? LastError { get; set; }

        public ScheduledJob ToScheduledJob() =>
            new(Id, Envelope, DueAt, Attempt, DeduplicationKey, IsRunning, LastError);
    }

    private sealed class RecurringState(
        RecurringJobDefinition definition,
        DateTimeOffset nextRunAt
    )
    {
        public RecurringJobDefinition Definition { get; set; } = definition;

        public DateTimeOffset NextRunAt { get; set; } = nextRunAt;
    }
}
