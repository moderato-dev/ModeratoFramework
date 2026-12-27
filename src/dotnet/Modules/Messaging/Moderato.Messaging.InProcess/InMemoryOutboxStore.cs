
using System.Globalization;
using System.Text;
using Moderato.Context;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.InProcess;

/// <summary>A thread-safe <see cref="IOutboxStore"/> in memory, driven by <see cref="TimeProvider"/>. NOT durable and
/// NOT transactional: <see cref="Append"/> is visible at once and everything is lost on restart. For tests and "no
/// infrastructure" flow tests only; production uses <c>Moderato.EntityFrameworkCore.Outbox</c>. Passes
/// <c>OutboxStoreContract</c>.</summary>
public sealed class InMemoryOutboxStore : IOutboxStore,
    IDeadLetters
{
    private readonly TimeProvider _time;
    private readonly IOutboxSignal? _signal;
    private readonly Lock _lock = new();
    private readonly List<Row> _rows = [];
    private int _nextSequence;

    /// <summary>Creates an empty store.</summary>
    /// <param name="time">The clock for leases and retry times.</param>
    /// <param name="signal">Nudged on every append, as the relay would be after a commit; <see langword="null"/> = rely
    /// on polling.</param>
    public InMemoryOutboxStore(TimeProvider time, IOutboxSignal? signal = null)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _signal = signal;
    }

    /// <summary>Every message ever appended, in append order.</summary>
    public IReadOnlyList<InMemoryOutboxEntry> Entries
    {
        get
        {
            lock (_lock)
            {
                return [
                    .. _rows.Select(
                        row => new InMemoryOutboxEntry(
                            row.Envelope,
                            row.State,
                            row.FailedAttempts,
                            row.LastError,
                            row.RetryAt))
                ];
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>Visible at once: there is no transaction to commit.</remarks>
    public void Append(MessageEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        lock (_lock)
        {
            _rows.Add(new Row(envelope, _nextSequence++));
        }

        _signal?.Notify();
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<OutboxMessage>> LeaseBatchAsync(
        int maxCount,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            var leased = _rows
                .Where(
                    row => row.State == OutboxEntryState.Pending && (row.RetryAt is null || row.RetryAt <= now)
                        && (row.LeasedUntil is null || row.LeasedUntil <= now))
                .OrderBy(row => row.Envelope.OccurredAt)
                .ThenBy(row => row.Sequence)
                .Take(maxCount)
                .ToList();
            foreach (var row in leased)
            {
                row.LeasedUntil = now + leaseDuration;
            }

            return Task.FromResult<IReadOnlyList<OutboxMessage>>(
                [.. leased.Select(row => new OutboxMessage(row.Envelope, row.FailedAttempts))]);
        }
    }

    /// <inheritdoc/>
    public Task MarkSentAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messageIds);
        lock (_lock)
        {
            foreach (var row in _rows.Where(row => messageIds.Contains(row.Envelope.MessageId)))
            {
                row.State = OutboxEntryState.Sent;
                row.LeasedUntil = null;
                row.RetryAt = null;
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task MarkFailedAsync(
        Guid messageId,
        string lastError,
        DateTimeOffset? retryAt,
        CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (_rows.Find(row => row.Envelope.MessageId == messageId) is { State: not OutboxEntryState.Sent } row)
            {
                row.FailedAttempts++;
                row.LastError = lastError;
                row.RetryAt = retryAt;
                row.LeasedUntil = null;
                row.State = retryAt is null ? OutboxEntryState.DeadLettered : OutboxEntryState.Pending;
                row.DiedAt = retryAt is null ? _time.GetUtcNow() : null;
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task PostponeAsync(
        IReadOnlyCollection<Guid> messageIds,
        DateTimeOffset until,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messageIds);
        lock (_lock)
        {
            foreach (var row in _rows.Where(
                row => row.State == OutboxEntryState.Pending && messageIds.Contains(row.Envelope.MessageId)))
            {
                row.RetryAt = until;
                row.LeasedUntil = null;
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<OutboxBacklog> GetBacklogAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var pending = _rows.Where(row => row.State == OutboxEntryState.Pending).ToList();
            return Task.FromResult(new OutboxBacklog(
                pending.Count,
                _rows.Count(row => row.State == OutboxEntryState.DeadLettered),
                pending.Count == 0 ? null : pending.Min(row => row.Envelope.OccurredAt)));
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<DeadLetterEntry>> ListAsync(int take, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<DeadLetterEntry>>(
                [
                    .. _rows
                        .Where(row => row.State == OutboxEntryState.DeadLettered)
                        .OrderBy(row => row.DiedAt)
                        .ThenBy(row => row.Sequence)
                        .Take(take)
                        .Select(
                            row => new DeadLetterEntry(
                                row.Envelope.MessageId.ToString("D", CultureInfo.InvariantCulture),
                                row.Envelope.Type,
                                row.DiedAt ?? row.Envelope.OccurredAt,
                                row.LastError ?? string.Empty,
                                row.FailedAttempts,
                                row.Envelope.Source,
                                row.Envelope.Headers.GetValueOrDefault(ContextHeaders.TenantId)))
                ]);
        }
    }

    /// <inheritdoc/>
    public Task<DeadLetterContent?> GetContentAsync(string id, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var row = FindDead(id);
            return Task.FromResult(
                row is null ? null : new DeadLetterContent(id, Encoding.UTF8.GetString(row.Envelope.Body.Span)));
        }
    }

    /// <inheritdoc/>
    public Task<bool> ReplayAsync(string id, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (FindDead(id) is not { } row)
            {
                return Task.FromResult(false);
            }

            row.State = OutboxEntryState.Pending;
            row.FailedAttempts = 0;
            row.LastError = null;
            row.RetryAt = null;
            row.DiedAt = null;
        }

        _signal?.Notify();
        return Task.FromResult(true);
    }

    /// <inheritdoc/>
    public Task<bool> DiscardAsync(string id, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(FindDead(id) is { } row && _rows.Remove(row));
        }
    }

    private Row? FindDead(string id) =>
        Guid.TryParse(id, out var messageId)
            ? _rows.Find(row => row.Envelope.MessageId == messageId && row.State == OutboxEntryState.DeadLettered)
            : null;

    private sealed class Row(
        MessageEnvelope envelope,
        int sequence
    )
    {
        public MessageEnvelope Envelope { get; } = envelope;

        public int Sequence { get; } = sequence;

        public OutboxEntryState State { get; set; }

        public int FailedAttempts { get; set; }

        public string? LastError { get; set; }

        public DateTimeOffset? RetryAt { get; set; }

        public DateTimeOffset? LeasedUntil { get; set; }

        public DateTimeOffset? DiedAt { get; set; }
    }
}
