using Microsoft.Extensions.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

// The stored values as they would be after an update of one layer.
internal sealed class UpdatedValues(
    ISettingValueSource? current,
    SettingLayer updatedLayer,
    string updatedScope,
    SettingsUpdate update
) : ISettingValueSource
{
    public string? Find(SettingLayer layer, string scope, string key) =>
        IsUpdated(layer, scope) && update.Values.TryGetValue(key, out var value)
            ? value
            : current?.Find(layer, scope, key);

    public StoredSettingLimit? FindLimit(SettingLayer layer, string scope, string key) =>
        IsUpdated(layer, scope) && update.Limits.TryGetValue(key, out var limit)
            ? limit
            : current?.FindLimit(layer, scope, key);

    public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);

    private bool IsUpdated(SettingLayer layer, string scope) => layer == updatedLayer && scope == updatedScope;
}
