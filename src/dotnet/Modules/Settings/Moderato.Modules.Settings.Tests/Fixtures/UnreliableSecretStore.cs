using Moderato.Settings;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Settings.Tests.Fixtures;

// Fails after the value arrived, as a call that times out can.
public sealed class UnreliableSecretStore : ISecretStore
{
    private readonly InMemorySecretStore _inner = new();

    public Action<string>? AfterWrite { get; set; }

    public bool IsUnreadable { get; set; }

    public async Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _inner.SetAsync(name, value, cancellationToken);
        AfterWrite?.Invoke(name);
    }

    public Task<string?> FindAsync(string name, CancellationToken cancellationToken) =>
        IsUnreadable
            ? throw new InvalidOperationException($"The secret '{name}' cannot be decrypted.")
            : _inner.FindAsync(name, cancellationToken);

    public async Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _inner.DeleteAsync(name, cancellationToken);
        AfterWrite?.Invoke(name);
    }
}
