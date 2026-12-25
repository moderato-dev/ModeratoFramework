using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.AuthorizationServer.Tests;

// The settings an admin changed, without the settings module.
internal sealed class AdminChoices : ISettingValueSource
{
    private readonly ConcurrentDictionary<(SettingLayer, string, string), string> _values = new();
    private ConfigurationReloadToken _changed = new();

    public void Set(SettingLayer layer, string scope, string setting, string json)
    {
        SetKey(layer, scope, $"{McpClientSettings.Section}:{setting}", json);
    }

    public void SetKey(SettingLayer layer, string scope, string key, string json)
    {
        _values[(layer, scope, key)] = json;
        Interlocked.Exchange(ref _changed, new ConfigurationReloadToken()).OnReload();
    }

    public string? Find(SettingLayer layer, string scope, string key) => _values.GetValueOrDefault((layer, scope, key));

    public StoredSettingLimit? FindLimit(SettingLayer layer, string scope, string key) => null;

    public IChangeToken GetReloadToken() => _changed;
}
