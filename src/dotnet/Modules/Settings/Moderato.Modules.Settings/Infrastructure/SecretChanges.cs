using Microsoft.Extensions.Logging;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Infrastructure;

internal sealed partial class SecretChanges(
    Func<ISecretStore?> secretStore,
    ILogger<SecretChanges> logger
)
{
    public async Task SaveAsync(IReadOnlyDictionary<string, SecretValue?> secrets, CancellationToken cancellationToken)
    {
        if (secrets.Count == 0)
            return;

        var store = secretStore()
            ?? throw new InvalidOperationException($"The host has no secret store for '{secrets.Keys.First()}'.");
        var previous = new List<PreviousSecret>();
        foreach (var name in secrets.Keys)
            previous.Add(await FindPreviousAsync(store, name, cancellationToken).ConfigureAwait(false));

        var started = 0;
        try
        {
            foreach (var secret in previous)
            {
                started++;
                await WriteAsync(store, secret.Name, secrets[secret.Name]?.Reveal(), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch
        {
            // The failed one too: a call that timed out or was cancelled may have reached the store.
            foreach (var secret in previous.Take(started).Reverse())
                await RestoreAsync(store, secret).ConfigureAwait(false);
            throw;
        }
    }

    private static Task WriteAsync(
        ISecretStore store,
        string name,
        string? value,
        CancellationToken cancellationToken) =>
        value is null
            ? store.DeleteAsync(name, cancellationToken)
            : store.SetAsync(name, value, cancellationToken);

    private async Task<PreviousSecret> FindPreviousAsync(
        ISecretStore store,
        string name,
        CancellationToken cancellationToken)
    {
        try
        {
            var value = await store.FindAsync(name, cancellationToken).ConfigureAwait(false);
            return new PreviousSecret(name, value, isKnown: true);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Setting it again is how an admin repairs a secret that cannot be decrypted.
            LogPreviousUnreadable(exception, name);
            return new PreviousSecret(name, value: null, isKnown: false);
        }
    }

    private async Task RestoreAsync(ISecretStore store, PreviousSecret secret)
    {
        if (!secret.IsKnown)
        {
            LogNotRestored(exception: null, secret.Name);
            return;
        }

        try
        {
            await WriteAsync(store, secret.Name, secret.Value, CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Any store error: the others must still be restored, and the first error is thrown.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogNotRestored(exception, secret.Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "The previous value of secret {Name} cannot be read: it is replaced, and not restored on a failure")]
    private partial void LogPreviousUnreadable(Exception exception, string name);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "A change failed and secret {Name} could not be restored: set it again")]
    private partial void LogNotRestored(Exception? exception, string name);

    // A class, not a record: a record would print the value.
    private sealed class PreviousSecret(
        string name,
        string? value,
        bool isKnown
    )
    {
        public string Name { get; } = name;

        public string? Value { get; } = value;

        public bool IsKnown { get; } = isKnown;
    }
}
