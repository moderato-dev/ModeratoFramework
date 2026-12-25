using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Results;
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

    /// <summary>Whether the settings class accepts the values of a scope (<see cref="ISettingValueSource"/>) after
    /// <paramref name="update"/> of one layer: reading them fails otherwise.</summary>
    public abstract bool IsValidAfter(
        IServiceProvider services,
        SettingLayer layer,
        string scope,
        SettingsUpdate update);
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

    /// <inheritdoc />
    public override bool IsValidAfter(
        IServiceProvider services,
        SettingLayer layer,
        string scope,
        SettingsUpdate update)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(update);
        var updated = new UpdatedValues(services.GetService<ISettingValueSource>(), layer, scope, update);
        return !Validate(services, scope, updated).Failed;
    }

    /// <summary>Checks a change of one layer against the limits and locks above it and the validation of the class.
    /// Throws when the layer may not change the setting, or a limit has another type.</summary>
    /// <returns>What to store.</returns>
    public Result<SettingsUpdate, ChangeSettingsError> Check(
        IServiceProvider services,
        SettingLayer layer,
        string scope,
        SettingChanges<TSettings> changes)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(changes);

        var current = services.GetService<ISettingValueSource>();
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        var secrets = new Dictionary<string, SecretValue?>(StringComparer.Ordinal);
        foreach (var change in changes.All)
        {
            var setting = SettingToChange(change.Property, layer);
            var value = change.Value;
            if (setting.IsSecret)
            {
                // The new version makes a replaced secret a change: audited, and seen by every instance.
                var name = setting.SecretNameIn(layer, scope);
                secrets.Add(name, value as SecretValue);
                value = new SecretReference(name, Guid.CreateVersion7().ToString());
            }

            values.Add(setting.Key, change.IsReset ? null : setting.Write(value));
        }

        var update = new SettingsUpdate(
            values,
            secrets,
            changes.Limits.ToDictionary(
                change => SettingToLimit(change.Property, layer).Key,
                change => Merge(current?.FindLimit(layer, scope, KeyOf(change.Property)), change),
                StringComparer.Ordinal),
            changes.Limits.Where(change => change.Correction is not null).ToDictionary(
                change => KeyOf(change.Property),
                change => change.Correction!.Value,
                StringComparer.Ordinal));
        var updated = new UpdatedValues(current, layer, scope, update);
        var configured = Configured(services, scope);

        foreach (var property in changes.All.Select(change => change.Property)
            .Union(changes.Limits.Select(change => change.Property)))
        {
            var limit = changes.Limits.FirstOrDefault(change => change.Property == property)?.Limit;
            if (Refusal(Setting(property), configured, limit, layer, scope, updated) is { } error)
                return error;
        }

        if (changes.Limits.FirstOrDefault(change => change.Correction == SettingCorrection.Nearest
            && !Setting(change.Property).HasNearest(
                LimitOf(Setting(change.Property), configured, updated, scope).Limit)) is { } unordered)
        {
            return new ChangeSettingsError(new SettingsErrors.Invalid(
                $"'{unordered.Property}' has no nearest value: only a number or duration with a range has."));
        }

        return Validate(services, scope, updated) is { Failed: true } validation
            ? new ChangeSettingsError(new SettingsErrors.Invalid(validation.FailureMessage))
            : update;
    }

    internal ResolvedSetting Resolve(IServiceProvider services, string scope, string property)
    {
        var setting = Setting(property);
        var isConfigured = services.GetRequiredService<IConfiguration>().GetSection(setting.Key).Exists();
        return ResolvedSetting.Of(
            setting,
            setting.GetValue(Configured(services, scope)),
            isConfigured ? SettingLayer.Configuration : SettingLayer.Code,
            services.GetService<ISettingValueSource>(),
            scope);
    }

    private static ChangeSettingsError? Refusal(
        SettingDefinition setting,
        TSettings configured,
        SettingLimit? newLimit,
        SettingLayer layer,
        string scope,
        UpdatedValues updated)
    {
        var (above, lockedBy) = LimitOf(setting, configured, updated, scope, last: layer - 1);
        if (lockedBy is { } by)
            return new SettingsErrors.Locked(setting.Property, by);

        if (newLimit is not null)
        {
            setting.ThrowIfOtherType(newLimit);
            if (setting.ProblemWith(newLimit) is { } problem)
                return new SettingsErrors.Invalid(problem);

            if (!newLimit.IsWithin(above))
                return new SettingsErrors.LimitWidened(setting.Property, above!);
        }

        // Its own value, also the one it had already: a layer that tightens its limit changes that in the same call.
        if (updated.Find(layer, scope, setting.Key) is not { } json)
            return null;

        if (!setting.TryRead(json, setting.SecretNameIn(layer, scope), out var value))
            return new SettingsErrors.Invalid($"'{setting.Property}' has no valid value.");

        var limit = LimitOf(setting, configured, updated, scope, last: layer).Limit;
        if (limit.Fits(value))
            return null;

        return new SettingsErrors.OutsideLimit(setting.Property, limit!);
    }

    private static (SettingLimit? Limit, SettingLayer? LockedBy) LimitOf(
        SettingDefinition setting,
        TSettings configured,
        ISettingValueSource updated,
        string scope,
        SettingLayer last = SettingLayer.User) =>
        ResolvedSetting.LimitOf(setting, setting.GetValue(configured), updated, scope, last);

    private static StoredSettingLimit? Merge(StoredSettingLimit? current, SettingLimitChange change)
    {
        var merged = new StoredSettingLimit(
            change.HasNewLimit ? change.Limit?.ToJson() : current?.Limit,
            change.IsLocked ?? current?.IsLocked ?? false);
        return merged is { Limit: null, IsLocked: false } ? null : merged;
    }

    // Not from IOptionsMonitor: it throws on a stored value that is no longer valid, which a change may repair.
    private ValidateOptionsResult Validate(IServiceProvider services, string scope, ISettingValueSource updated)
    {
        var candidate = Configured(services, scope);
        foreach (var postConfigure in services.GetServices<IPostConfigureOptions<TSettings>>())
        {
            if (postConfigure is StoredSettings<TSettings>)
                new StoredSettings<TSettings>(this, updated).PostConfigure(scope, candidate);
            else
                postConfigure.PostConfigure(scope, candidate);
        }

        var failures = services.GetServices<IValidateOptions<TSettings>>()
            .Select(validator => validator.Validate(scope, candidate))
            .Where(result => result.Failed)
            .SelectMany(result => result.Failures ?? [])
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    // The values of code and configuration. A scope is an options name: the platform's is the default one.
    private static TSettings Configured(IServiceProvider services, string scope)
    {
        var settings = new TSettings();
        foreach (var configure in services.GetServices<IConfigureOptions<TSettings>>())
        {
            if (configure is IConfigureNamedOptions<TSettings> named)
                named.Configure(scope, settings);
            else if (scope == Options.DefaultName)
                configure.Configure(settings);
        }

        return settings;
    }

    private SettingDefinition Setting(string property) =>
        Settings.FirstOrDefault(setting => setting.Property == property)
        ?? throw new InvalidOperationException($"'{Section}' has no setting '{property}'.");

    private string KeyOf(string property) => Setting(property).Key;

    private SettingDefinition SettingToChange(string property, SettingLayer layer)
    {
        var setting = Setting(property);
        return setting.Layers.Contains(layer)
            ? setting
            : throw new InvalidOperationException($"'{setting.Key}' may not be set in the {layer} layer.");
    }

    // Also for a setting only a later layer sets: the platform limits what tenants choose.
    private SettingDefinition SettingToLimit(string property, SettingLayer layer)
    {
        var setting = Setting(property);
        return setting.Layers.Any(allowed => allowed >= layer)
            ? setting
            : throw new InvalidOperationException(
                $"'{setting.Key}' cannot be limited in the {layer} layer: neither it nor a later layer sets it.");
    }
}
