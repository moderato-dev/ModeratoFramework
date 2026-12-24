using System.Collections.Concurrent;
using Moderato.Settings;

namespace Moderato.Testing.Integration;

/// <summary>A secret store for tests, in memory. A module host has it by default; an app's fixture replaces the real
/// one: <c>factory.ReplaceService&lt;ISecretStore&gt;(new InMemorySecretStore())</c>.</summary>
public sealed class InMemorySecretStore : ISecretStore
{
    private readonly ConcurrentDictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
        _values[name] = value;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<string?> FindAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(_values.GetValueOrDefault(name));

    /// <inheritdoc />
    public Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        _values.TryRemove(name, out _);
        return Task.CompletedTask;
    }
}
