using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Application;

internal interface ISettingValueStore
{
    // A null value removes the layer's own value.
    Task SaveAsync(
        SettingLayer layer,
        string scope,
        IReadOnlyDictionary<string, string?> values,
        CancellationToken cancellationToken);
}
