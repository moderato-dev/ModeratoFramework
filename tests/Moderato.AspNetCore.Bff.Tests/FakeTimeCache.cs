using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// An <see cref="IDistributedCache"/> that expires entries on the test's clock, and shows what it holds.
/// </summary>
internal sealed class FakeTimeCache(
    TimeProvider time
) : IDistributedCache
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public IReadOnlyList<string> Keys => [.. _entries.Keys];

    public IReadOnlyList<byte[]> Values => [.. _entries.Values.Select(entry => entry.Value)];

    public DateTimeOffset AbsoluteExpirationOf(string key) => _entries[key].Absolute;

    public byte[]? Get(string key) => Read(key);

    private byte[]? Read(string key)
    {
        if (!_entries.TryGetValue(key, out var entry))
            return null;

        var now = time.GetUtcNow();
        if (entry.Absolute <= now || now - entry.LastAccess >= entry.Sliding)
        {
            _entries.TryRemove(key, out _);
            return null;
        }

        entry.LastAccess = now;
        return entry.Value;
    }

    public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Read(key));

    public void Refresh(string key) => Read(key);

    public Task RefreshAsync(string key, CancellationToken token = default) => Task.FromResult(Read(key));

    public void Remove(string key) => _entries.TryRemove(key, out _);

    public Task RemoveAsync(string key, CancellationToken token = default)
    {
        Remove(key);
        return Task.CompletedTask;
    }

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
        _entries[key] = new Entry(
            value,
            options.AbsoluteExpiration ?? DateTimeOffset.MaxValue,
            options.SlidingExpiration ?? TimeSpan.MaxValue)
        { LastAccess = time.GetUtcNow() };

    public Task SetAsync(
        string key,
        byte[] value,
        DistributedCacheEntryOptions options,
        CancellationToken token = default)
    {
        Set(key, value, options);
        return Task.CompletedTask;
    }

    private sealed record Entry(byte[] Value, DateTimeOffset Absolute, TimeSpan Sliding)
    {
        public DateTimeOffset LastAccess { get; set; }
    }
}
