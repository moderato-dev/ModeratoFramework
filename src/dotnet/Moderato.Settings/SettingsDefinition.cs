using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

/// <summary>A module's settings class as defined with <c>AddSettings</c>: what exists, who may change it. The settings
/// module reads every registered definition (singletons).</summary>
public abstract class SettingsDefinition
{
    private readonly IReadOnlyDictionary<SettingLayer, string> _permissions;

    private protected SettingsDefinition(
        string section,
        IReadOnlyList<SettingDefinition> settings,
        IReadOnlyDictionary<SettingLayer, string> permissions)
    {
        Section = section;
        Settings = settings;
        _permissions = permissions;
    }

    /// <summary>The configuration section, the prefix of every key.</summary>
    public string Section { get; }

    /// <summary>The settings class.</summary>
    public abstract Type SettingsType { get; }

    /// <summary>The settings, one per property.</summary>
    public IReadOnlyList<SettingDefinition> Settings { get; }

    /// <summary>The permission a user needs to change settings in this layer.</summary>
    /// <exception cref="InvalidOperationException">No setting of this class may be set in that layer.</exception>
    public string PermissionFor(SettingLayer layer) =>
        _permissions.TryGetValue(layer, out var permission)
            ? permission
            : throw new InvalidOperationException($"No setting of '{Section}' may be set in the {layer} layer.");
}

/// <summary>The definition of <typeparamref name="TSettings"/>.</summary>
/// <typeparam name="TSettings">The settings class.</typeparam>
public sealed class SettingsDefinition<TSettings> : SettingsDefinition
    where TSettings : class, new()
{
    internal SettingsDefinition(
        string section,
        IReadOnlyList<SettingDefinition> settings,
        IReadOnlyDictionary<SettingLayer, string> permissions)
        : base(section, settings, permissions)
    {
    }

    /// <inheritdoc />
    public override Type SettingsType => typeof(TSettings);

    /// <summary>Validates the current values with <paramref name="changes"/> applied.</summary>
    /// <param name="services">The service provider of the scope.</param>
    /// <param name="optionsName">The tenant ID, or <see cref="Options.DefaultName"/> for the platform.</param>
    /// <param name="changes">The new values; a reset setting has the value it falls back to, a
    /// new secret only a reference.</param>
    public ValidateOptionsResult Validate(
        IServiceProvider services,
        string optionsName,
        SettingChanges<TSettings> changes)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(optionsName);
        ArgumentNullException.ThrowIfNull(changes);

        // Not from IOptionsMonitor: it throws on a stored value that is no longer valid, which this may repair.
        var candidate = new TSettings();
        foreach (var configure in services.GetServices<IConfigureOptions<TSettings>>())
        {
            if (configure is IConfigureNamedOptions<TSettings> named)
                named.Configure(optionsName, candidate);
            else if (optionsName == Options.DefaultName)
                configure.Configure(candidate);
        }

        var resets = changes.All.Where(change => change.IsReset).Select(change => change.Property)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var postConfigure in services.GetServices<IPostConfigureOptions<TSettings>>())
        {
            if (postConfigure is StoredSettings<TSettings> stored)
                stored.PostConfigure(optionsName, candidate, resets);
            else
                postConfigure.PostConfigure(optionsName, candidate);
        }

        foreach (var change in changes.All.Where(change => !change.IsReset))
        {
            var setting = Settings.Single(setting => setting.Property == change.Property);
            setting.SetValue(
                candidate,
                change.Value is SecretValue ? new SecretReference(setting.Key, Version: "new") : change.Value);
        }

        var failures = services.GetServices<IValidateOptions<TSettings>>()
            .Select(validator => validator.Validate(optionsName, candidate))
            .Where(result => result.Failed)
            .SelectMany(result => result.Failures ?? [])
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
