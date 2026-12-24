using Microsoft.Extensions.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

internal sealed class StoredValues : ISettingValueSource, IDisposable
{
    private readonly Dictionary<(SettingLayer, string, string), string> _values = [];
    private readonly Dictionary<(SettingLayer, string, string), StoredSettingLimit> _limits = [];
    private CancellationTokenSource _reload = new();

    public string? Find(SettingLayer layer, string scope, string key) => _values.GetValueOrDefault((layer, scope, key));

    public StoredSettingLimit? FindLimit(SettingLayer layer, string scope, string key) =>
        _limits.GetValueOrDefault((layer, scope, key));

    public IChangeToken GetReloadToken() => new CancellationChangeToken(_reload.Token);

    public void Store(SettingLayer layer, string scope, string key, string json)
    {
        _values[(layer, scope, key)] = json;
        SignalReload();
    }

    public void Limit(SettingLayer layer, string scope, string key, SettingLimit? limit, bool isLocked = false)
    {
        _limits[(layer, scope, key)] = new StoredSettingLimit(limit?.ToJson(), isLocked);
        SignalReload();
    }

    public void Dispose() => _reload.Dispose();

    private void SignalReload()
    {
        var previous = _reload;
        _reload = new CancellationTokenSource();
        previous.Cancel();
        previous.Dispose();
    }
}
