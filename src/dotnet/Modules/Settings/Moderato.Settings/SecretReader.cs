using Microsoft.Extensions.Configuration;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

// The store is created on first use: a secret from the configuration needs no vault.
internal sealed class SecretReader(
    IConfiguration configuration,
    Func<ISecretStore?> store
) : ISecretReader
{
    private const string ConfigurationPrefix = nameof(SettingLayer.Configuration) + "/";

    public static SecretReference InConfiguration(string path) => new(ConfigurationPrefix + path, string.Empty);

    public async Task<string> ReadAsync(SecretReference reference, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var value = reference.Name.StartsWith(ConfigurationPrefix, StringComparison.Ordinal)
            ? configuration[reference.Name[ConfigurationPrefix.Length..]]
            : await FindInStoreAsync(reference.Name, cancellationToken).ConfigureAwait(false);
        return value ?? throw new InvalidOperationException(
            $"The secret '{reference.Name}' is set, but its value is not there any more: set it again.");
    }

    private Task<string?> FindInStoreAsync(string name, CancellationToken cancellationToken) =>
        store() is { } secretStore
            ? secretStore.FindAsync(name, cancellationToken)
            : throw new InvalidOperationException($"The host has no secret store for '{name}'.");
}
