using Microsoft.Extensions.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

internal sealed class StoredValues : ISettingValueSource, IDisposable
{
    private readonly Dictionary<(SettingLayer, string, string), string> _values = [];
    private CancellationTokenSource _reload = new();

    public string? Find(SettingLayer layer, string scope, string key) => _values.GetValueOrDefault((layer, scope, key));

    public IChangeToken GetReloadToken() => new CancellationChangeToken(_reload.Token);

    public void Store(SettingLayer layer, string scope, string key, string json)
    {
        _values[(layer, scope, key)] = json;
        var previous = _reload;
        _reload = new CancellationTokenSource();
        previous.Cancel();
        previous.Dispose();
    }

    public void Dispose() => _reload.Dispose();
}
