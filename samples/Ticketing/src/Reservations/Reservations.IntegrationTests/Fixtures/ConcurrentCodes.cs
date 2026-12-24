using System.Collections.Concurrent;

namespace Reservations.IntegrationTests.Fixtures;

public sealed class ConcurrentCodes
{
    private readonly ConcurrentDictionary<string, bool> _pending = new(StringComparer.Ordinal);
    public void Before(string code) => _pending[code] = true;

    internal bool Take(string code) => _pending.TryRemove(code, out _);
}
