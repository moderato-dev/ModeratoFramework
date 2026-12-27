using System.Collections.Concurrent;
using Moderato.Units.Abstractions;

namespace Moderato.Units.EntityFrameworkCore;

internal sealed class UnitTreeCache(
    TimeProvider time
)
{
    // A change on another instance is seen within this time; on this instance at once (Evict).
    internal static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<Guid, Entry> _tenants = new();
    private long _generation;

    public long Generation => Volatile.Read(ref _generation);

    public UnitTree? Find(Guid tenantId) =>
        _tenants.TryGetValue(tenantId, out var entry) && time.GetElapsedTime(entry.LoadedAt) < MaxAge
            ? entry.Units
            : null;

    // What was read before a change must not come back after it: the generation says whether one happened since.
    public void Keep(Guid tenantId, UnitTree units, long generation)
    {
        var entry = new Entry(units, time.GetTimestamp());
        _tenants[tenantId] = entry;
        if (generation != Generation)
            _tenants.TryRemove(KeyValuePair.Create(tenantId, entry));
    }

    public void Evict()
    {
        Interlocked.Increment(ref _generation);
        _tenants.Clear();
    }

    private sealed record Entry(UnitTree Units, long LoadedAt);
}
