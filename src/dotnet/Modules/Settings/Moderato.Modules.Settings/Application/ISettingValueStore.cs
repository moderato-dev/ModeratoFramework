using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Application;

internal interface ISettingValueStore
{
    // A null value removes the layer's own value; secrets go by name to the host's secret store.
    Task SaveAsync(
        SettingLayer layer,
        string scope,
        IReadOnlyDictionary<string, string?> values,
        IReadOnlyDictionary<string, SecretValue?> secrets,
        CancellationToken cancellationToken);
}
