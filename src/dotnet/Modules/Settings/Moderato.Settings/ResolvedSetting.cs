using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

internal sealed record ResolvedSetting(
    object? Value,
    SettingLayer SetIn,
    SettingLimit? Limit,
    SettingLayer? LockedBy
)
{
    // start: the value of code and configuration. The last value that fits the limits, or can be brought within them,
    // is in use.
    public static ResolvedSetting Of(
        SettingDefinition setting,
        object? start,
        SettingLayer startLayer,
        ISettingValueSource? source,
        string scope)
    {
        var values = new List<(SettingLayer Layer, object? Value)> { (startLayer, start) };
        foreach (var (layer, layerScope) in LayersOf(source, scope))
        {
            if (setting.Layers.Contains(layer)
                && source!.Find(layer, layerScope, setting.Key) is { } json
                && setting.TryRead(json, setting.SecretNameIn(layer, layerScope), out var value))
            {
                values.Add((layer, value));
            }

            if (source!.FindLimit(layer, layerScope, setting.Key) is { IsLocked: true })
                break;
        }

        var (limit, lockedBy) = LimitOf(setting, start, source, scope);
        for (var i = values.Count - 1; i >= 0; i--)
        {
            var (layer, value) = values[i];
            if (limit.Fits(value))
                return new ResolvedSetting(value, layer, limit, lockedBy);

            if (limit!.NearestTo(value) is { } nearest)
                return new ResolvedSetting(nearest, layer, limit, lockedBy);
        }

        return new ResolvedSetting(setting.Fallback(limit!, start), startLayer, limit, lockedBy);
    }

    // What the layers up to and including `last` allow together; below a lock nothing counts any more.
    public static (SettingLimit? Limit, SettingLayer? LockedBy) LimitOf(
        SettingDefinition setting,
        object? start,
        ISettingValueSource? source,
        string scope,
        SettingLayer last = SettingLayer.User)
    {
        var limit = setting.Limit;
        if (setting.IsOnlyLoweredByTenants && !string.IsNullOrEmpty(scope))
        {
            var platform = Of(setting, start, SettingLayer.Code, source, ISettingValueSource.PlatformScope).Value;
            limit = limit.Narrow(new SettingLimit(minimum: null, platform, choices: null));
        }

        foreach (var (layer, layerScope) in LayersOf(source, scope).Where(l => l.Layer <= last))
        {
            if (source!.FindLimit(layer, layerScope, setting.Key) is not { } stored)
                continue;

            limit = limit.Narrow(setting.ReadLimit(stored.Limit));
            if (stored.IsLocked)
                return (limit, layer);
        }

        return (limit, null);
    }

    private static IEnumerable<(SettingLayer Layer, string Scope)> LayersOf(ISettingValueSource? source, string scope)
    {
        if (source is null)
            yield break;

        yield return (SettingLayer.Platform, ISettingValueSource.PlatformScope);
        if (!string.IsNullOrEmpty(scope))
            yield return (SettingLayer.Tenant, scope);
    }
}
