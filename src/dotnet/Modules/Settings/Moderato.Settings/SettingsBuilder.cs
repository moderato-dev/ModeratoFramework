using System.Linq.Expressions;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

/// <summary>Defines the settings of one class (<c>AddSettings</c>). The type and the default come from the property and
/// its initial value; every property that can be set needs a definition.</summary>
/// <typeparam name="TSettings">The settings class.</typeparam>
public sealed class SettingsBuilder<TSettings>
    where TSettings : class, new()
{
    private readonly Dictionary<string, IReadOnlyList<SettingLayer>> _layers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SettingLimit> _limits = new(StringComparer.Ordinal);
    private readonly HashSet<string> _onlyLowered = new(StringComparer.Ordinal);
    private readonly Dictionary<SettingLayer, string> _permissions = [];

    internal SettingsBuilder()
    {
    }

    /// <summary>Defines a setting and the layers that may set it while the app runs; no layers: only code and
    /// configuration.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    /// <param name="layers"><see cref="SettingLayer.Platform"/>, <see cref="SettingLayer.Tenant"/> or both.</param>
    /// <exception cref="ArgumentException">Defined twice, or another layer is listed.</exception>
    public SettingsBuilder<TSettings> Setting<TValue>(
        Expression<Func<TSettings, TValue>> setting,
        params IEnumerable<SettingLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        var property = SettingProperty.NameOf(setting);
        var allowed = layers.Distinct().Order().ToList();
        if (allowed.Any(layer => layer <= SettingLayer.Configuration))
        {
            throw new ArgumentException(
                $"'{property}': code and configuration always set a default; list only the layers after them.",
                nameof(layers));
        }

        if (allowed.Find(layer => layer is not (SettingLayer.Platform or SettingLayer.Tenant)) is var other
            && other != default)
        {
            throw new ArgumentException(
                $"'{property}': nothing can be stored in the {other} layer yet; list only Platform and Tenant.",
                nameof(layers));
        }

        if (!_layers.TryAdd(property, allowed))
            throw new ArgumentException($"'{property}' is defined twice.", nameof(setting));

        return this;
    }

    /// <summary>Limits a setting in every layer, configuration included. A layer can only narrow it. Tightened later:
    /// add a correction to the app's Migrator.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    /// <param name="limit">The limit, in the type of the property.</param>
    /// <exception cref="ArgumentException">Limited twice.</exception>
    public SettingsBuilder<TSettings> Limit<TValue>(Expression<Func<TSettings, TValue>> setting, SettingLimit limit)
    {
        ArgumentNullException.ThrowIfNull(limit);
        var property = SettingProperty.NameOf(setting);
        return _limits.TryAdd(property, limit)
            ? this
            : throw new ArgumentException($"'{property}' is limited twice.", nameof(setting));
    }

    /// <summary>Tenants can only lower the platform's value: it is their highest one, also when the platform lowers it
    /// later. For a number or <see cref="TimeSpan"/>.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.CallsPerMinute</c>.</param>
    public SettingsBuilder<TSettings> OnlyLoweredByTenants<TValue>(Expression<Func<TSettings, TValue>> setting)
    {
        _onlyLowered.Add(SettingProperty.NameOf(setting));
        return this;
    }

    /// <summary>The module's permission to change these settings in <paramref name="layer"/>, declared with
    /// <c>AddPermissions</c> too. Every layer a setting lists needs one.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="permission"><c>&lt;module&gt;.settings.manage-platform</c> or
    /// <c>&lt;module&gt;.settings.manage-tenant</c>.</param>
    public SettingsBuilder<TSettings> ChangedWith(SettingLayer layer, string permission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        _permissions[layer] = permission;
        return this;
    }

    internal SettingsDefinition<TSettings> Build(string section)
    {
        var properties = typeof(TSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true })
            .ToList();
        if (properties.Find(property => !_layers.ContainsKey(property.Name)) is { } undefined)
        {
            throw new InvalidOperationException(
                $"'{section}': {typeof(TSettings).Name}.{undefined.Name} is not defined. Add .Setting(s => "
                + $"s.{undefined.Name}, ...) with the layers that may set it, or none.");
        }

        if (_layers.Keys.FirstOrDefault(name => properties.TrueForAll(p => p.Name != name)) is { } readOnly)
            throw new InvalidOperationException($"'{section}': '{readOnly}' has no public setter.");

        if (properties.Find(property => property.PropertyType.GetElementType() == typeof(SecretReference)
            || property.PropertyType.GenericTypeArguments.Contains(typeof(SecretReference))) is { } secrets)
        {
            throw new InvalidOperationException(
                $"'{section}': {typeof(TSettings).Name}.{secrets.Name} holds several secrets; give each its own "
                + "property.");
        }

        if (_layers.Values.SelectMany(layers => layers).FirstOrDefault(
            layer => !_permissions.ContainsKey(layer)) is var open && open != default)
        {
            throw new InvalidOperationException(
                $"'{section}': settings can be changed in the {open} layer, but no permission guards it. Add "
                + $".ChangedWith(SettingLayer.{open}, permission).");
        }

        var settings = properties.ConvertAll(property => new SettingDefinition(
            KeyOf(section, property.Name),
            property,
            _layers[property.Name],
            _limits.GetValueOrDefault(property.Name),
            _onlyLowered.Contains(property.Name)));
        foreach (var setting in settings)
            EnsureLimit(setting);

        return new SettingsDefinition<TSettings>(section, settings, _permissions);
    }

    private static void EnsureLimit(SettingDefinition setting)
    {
        if (setting is { IsOnlyLoweredByTenants: true, IsAmount: false })
            throw new InvalidOperationException($"'{setting.Key}' is not a number or TimeSpan: it cannot be lowered.");

        if (setting.Limit is not { } limit)
            return;

        setting.ThrowIfOtherType(limit);
        if (setting.ProblemWith(limit) is { } problem)
            throw new InvalidOperationException(problem);

        if (!limit.Fits(setting.GetValue(new TSettings())))
            throw new InvalidOperationException($"The default of '{setting.Key}' is outside its limit ({limit}).");
    }

    private static string KeyOf(string section, string property)
    {
        var key = ConfigurationPath.Combine(section, property);
        return key.Length <= SettingDefinition.KeyMaxLength
            ? key
            : throw new InvalidOperationException(
                $"The setting key '{key}' is longer than {SettingDefinition.KeyMaxLength} characters.");
    }
}
