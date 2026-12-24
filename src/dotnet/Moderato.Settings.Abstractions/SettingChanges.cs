using System.Linq.Expressions;

namespace Moderato.Settings.Abstractions;

/// <summary>The settings to change in one call of <see cref="ISettingsWriter"/>.</summary>
/// <typeparam name="TSettings">The module's settings class.</typeparam>
public sealed class SettingChanges<TSettings>
    where TSettings : class, new()
{
    private readonly Dictionary<string, SettingChange> _changes = new(StringComparer.Ordinal);

    /// <summary>The changes, one per property; the last one of a property counts.</summary>
    public IReadOnlyCollection<SettingChange> All => _changes.Values;

    /// <summary>Gives a setting its own value in the layer.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    /// <param name="value">The new value.</param>
    /// <exception cref="ArgumentException">A secret setting: use <see cref="SetSecret"/>.</exception>
    public SettingChanges<TSettings> Set<TValue>(Expression<Func<TSettings, TValue>> setting, TValue value) =>
        typeof(TValue) == typeof(SecretReference)
            ? throw new ArgumentException($"'{setting}' is a secret: use SetSecret with its value.", nameof(setting))
            : Add(new SettingChange(SettingProperty.NameOf(setting), value, IsReset: false));

    /// <summary>Sets or replaces a secret: the value goes to the host's secret store, the setting keeps a reference.
    /// </summary>
    /// <param name="setting">The property: <c>s =&gt; s.ApiKey</c>.</param>
    /// <param name="value">The secret, not empty.</param>
    public SettingChanges<TSettings> SetSecret(
        Expression<Func<TSettings, SecretReference?>> setting,
        string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return Add(new SettingChange(SettingProperty.NameOf(setting), new SecretValue(value), IsReset: false));
    }

    /// <summary>Removes the layer's own value: the setting follows the layers above again.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    public SettingChanges<TSettings> Reset<TValue>(Expression<Func<TSettings, TValue>> setting) =>
        Add(new SettingChange(SettingProperty.NameOf(setting), Value: null, IsReset: true));

    private SettingChanges<TSettings> Add(SettingChange change)
    {
        _changes[change.Property] = change;
        return this;
    }
}

/// <summary>One changed setting.</summary>
/// <param name="Property">The property of the settings class.</param>
/// <param name="Value">The new value, a <see cref="SecretValue"/> for a secret; ignored for a reset.</param>
/// <param name="IsReset">Whether the layer's own value is removed.</param>
public sealed record SettingChange(string Property, object? Value, bool IsReset);
