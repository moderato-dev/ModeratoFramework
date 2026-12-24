using System.Linq.Expressions;

namespace Moderato.Settings.Abstractions;

/// <summary>The settings to change in one call of <see cref="ISettingsWriter"/>.</summary>
/// <typeparam name="TSettings">The module's settings class.</typeparam>
public sealed class SettingChanges<TSettings>
    where TSettings : class, new()
{
    private readonly Dictionary<string, SettingChange> _changes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SettingLimitChange> _limits = new(StringComparer.Ordinal);

    /// <summary>The changed values, one per property; the last one of a property counts.</summary>
    public IReadOnlyCollection<SettingChange> All => _changes.Values;

    /// <summary>The changed limits and locks, one per property.</summary>
    public IReadOnlyCollection<SettingLimitChange> Limits => _limits.Values;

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

    /// <summary>Limits the setting in this layer and the layers after it; replaces the layer's earlier limit. It can
    /// only be narrower than the limits above.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    /// <param name="limit">The limit, in the type of the property.</param>
    public SettingChanges<TSettings> Limit<TValue>(Expression<Func<TSettings, TValue>> setting, SettingLimit limit)
    {
        ArgumentNullException.ThrowIfNull(limit);
        return ChangeLimit(setting, change => change with { HasNewLimit = true, Limit = limit });
    }

    /// <summary>Removes the layer's own limit; those of the layers above stay.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    public SettingChanges<TSettings> RemoveLimit<TValue>(Expression<Func<TSettings, TValue>> setting) =>
        ChangeLimit(setting, change => change with { HasNewLimit = true, Limit = null });

    /// <summary>What to do with the tenants' values that the new limit of the platform no longer allows; needed when
    /// there are any (<see cref="ISettingsWriter.CountTenantsToCorrectAsync"/>).</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    /// <param name="correction">The choice of the platform admin.</param>
    public SettingChanges<TSettings> Correct<TValue>(
        Expression<Func<TSettings, TValue>> setting,
        SettingCorrection correction) =>
        ChangeLimit(setting, change => change with { Correction = correction });

    /// <summary>The layers after this one follow its value and can no longer change it. Their own values are kept
    /// and count again after <see cref="Unlock"/>.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    public SettingChanges<TSettings> Lock<TValue>(Expression<Func<TSettings, TValue>> setting) =>
        ChangeLimit(setting, change => change with { IsLocked = true });

    /// <summary>The layers after this one may set their own value again, within the limits.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    public SettingChanges<TSettings> Unlock<TValue>(Expression<Func<TSettings, TValue>> setting) =>
        ChangeLimit(setting, change => change with { IsLocked = false });

    private SettingChanges<TSettings> ChangeLimit<TValue>(
        Expression<Func<TSettings, TValue>> setting,
        Func<SettingLimitChange, SettingLimitChange> change)
    {
        var property = SettingProperty.NameOf(setting);
        _limits[property] = change(_limits.GetValueOrDefault(property) ?? new SettingLimitChange(property));
        return this;
    }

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

/// <summary>A changed limit or lock of one setting.</summary>
/// <param name="Property">The property of the settings class.</param>
public sealed record SettingLimitChange(string Property)
{
    /// <summary>Whether <see cref="Limit"/> replaces the layer's limit.</summary>
    public bool HasNewLimit { get; init; }

    /// <summary>The new limit; <see langword="null"/> removes it.</summary>
    public SettingLimit? Limit { get; init; }

    /// <summary>Locks or unlocks; <see langword="null"/>: as it was.</summary>
    public bool? IsLocked { get; init; }

    /// <summary>What to do with stored values that no longer fit.</summary>
    public SettingCorrection? Correction { get; init; }
}
