using Moderato.Idempotency.Abstractions;

namespace Moderato.Idempotency.AspNetCore;

/// <summary>
/// <see cref="IIdempotencyStore"/> in memory, thread-safe, for tests and development: one process, no transactions (the
/// handler's changes are not rolled back on abandon), lost on restart. Expired records are swept on access.
/// </summary>
/// <param name="time">The clock of expiry.</param>
public sealed class InMemoryIdempotencyStore(
    TimeProvider time
) : IIdempotencyStore
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private DateTimeOffset _nextSweep = DateTimeOffset.MinValue;

    /// <inheritdoc/>
    public Task<IdempotencyClaim> BeginAsync(IdempotencyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var now = time.GetUtcNow();
        lock (_lock)
        {
            Sweep(now);
            if (_entries.TryGetValue(request.Key.Id, out var entry) && entry.ExpiresAt > now)
            {
                return Task.FromResult(entry switch
                {
                    { Response: null } => IdempotencyClaim.InFlight,
                    _ when !string.Equals(
                        entry.RequestHash,
                        request.RequestHash,
                        StringComparison.Ordinal) => IdempotencyClaim.KeyReused,
                    _ => IdempotencyClaim.Completed(entry.Response),
                });
            }

            _entries[request.Key.Id] = new Entry(request.RequestHash, request.ExpiresAt, Response: null);
            return Task.FromResult(IdempotencyClaim.Claimed);
        }
    }

    /// <inheritdoc/>
    public Task CompleteAsync(IdempotencyKey key, IdempotentResponse response, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(response);

        lock (_lock)
        {
            if (!_entries.TryGetValue(key.Id, out var entry) || entry.Response is not null)
                throw new InvalidOperationException(
                    "Only a key this store claimed and did not complete can be completed.");

            var copy = new IdempotentResponse(
                response.StatusCode,
                new Dictionary<string, string>(response.Headers, StringComparer.OrdinalIgnoreCase),
                response.Body.ToArray());
            _entries[key.Id] = entry with { Response = copy };
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task AbandonAsync(IdempotencyKey key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);

        lock (_lock)
        {
            if (_entries.TryGetValue(key.Id, out var entry) && entry.Response is null)
                _entries.Remove(key.Id);
        }

        return Task.CompletedTask;
    }

    private void Sweep(DateTimeOffset now)
    {
        if (now < _nextSweep)
            return;

        _nextSweep = now + SweepInterval;
        foreach (var expired in _entries.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key).ToList())
        {
            _entries.Remove(expired);
        }
    }

    private sealed record Entry(string RequestHash, DateTimeOffset ExpiresAt, IdempotentResponse? Response);
}
