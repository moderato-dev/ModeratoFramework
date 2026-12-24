using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Settings;

// IOptionsSnapshot<T> for the tenant of the scope. Each name is read once, so a request sees one set of values.
internal sealed class ScopedSettings<TSettings>(
    IOptionsMonitor<TSettings> monitor,
    ITenantContext? tenantContext
) : IOptionsSnapshot<TSettings>
    where TSettings : class, new()
{
    private readonly ConcurrentDictionary<string, TSettings> _read = new(StringComparer.Ordinal);

    public TSettings Value => Get(tenantContext?.TenantId?.ToString());

    public TSettings Get(string? name) => _read.GetOrAdd(name ?? Options.DefaultName, monitor.Get);
}

// A change token names one options instance, and tenants have no fixed list of names. Every tenant inherits from the
// default name: when that one goes, all go.
internal sealed class SettingsCache<TSettings> : OptionsCache<TSettings>
    where TSettings : class, new()
{
    public override bool TryRemove(string? name)
    {
        if (!string.IsNullOrEmpty(name))
            return base.TryRemove(name);

        Clear();
        return true;
    }
}

internal sealed class SettingsChangeTokenSource<TSettings>(
    Func<IChangeToken> token
) : IOptionsChangeTokenSource<TSettings>
{
    public string Name => Options.DefaultName;

    public IChangeToken GetChangeToken() => token();
}

// Fails on read, not when resolved: ValidateOnStart asks the container for it.
internal sealed class UnchangingSettings<TSettings> : IOptions<TSettings>
    where TSettings : class, new()
{
    public TSettings Value => throw new InvalidOperationException(
        $"IOptions<{typeof(TSettings).Name}> never changes and knows no tenant: read settings with "
        + $"IOptionsSnapshot<{typeof(TSettings).Name}>.");
}

// .Validate(...) and .ValidateDataAnnotations() check the default name only: run them for a tenant's values too.
internal sealed class TenantSettingsValidator<TSettings>(
    IServiceProvider services
) : IValidateOptions<TSettings>
    where TSettings : class, new()
{
    public ValidateOptionsResult Validate(string? name, TSettings options)
    {
        if (string.IsNullOrEmpty(name))
            return ValidateOptionsResult.Skip;

        var failures = services.GetServices<IValidateOptions<TSettings>>()
            .Where(validator => validator is not TenantSettingsValidator<TSettings>)
            .Select(validator => validator.Validate(Options.DefaultName, options))
            .Where(result => result.Failed)
            .SelectMany(result => result.Failures ?? [])
            .ToList();
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
