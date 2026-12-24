using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

// The layers an admin changes at run time, kept within the limits. After every Configure, so the app's own Configure<T>
// stays a default. The name of the options is the tenant: IOptionsMonitor then caches per tenant.
internal sealed class StoredSettings<TSettings>(
    SettingsDefinition<TSettings> definition,
    ISettingValueSource? source
) : IPostConfigureOptions<TSettings>
    where TSettings : class, new()
{
    public void PostConfigure(string? name, TSettings options)
    {
        var scope = TenantOf(name)?.ToString() ?? ISettingValueSource.PlatformScope;
        foreach (var setting in definition.Settings)
        {
            var start = setting.GetValue(options);
            var resolved = ResolvedSetting.Of(setting, start, SettingLayer.Code, source, scope);
            if (!ReferenceEquals(resolved.Value, start))
                setting.SetValue(options, resolved.Value);
        }
    }

    private static TenantId? TenantOf(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        return TenantId.TryParse(name, null, out var tenantId)
            ? tenantId
            : throw new InvalidOperationException(
                $"'{name}' is not a tenant ID: settings are read by the default name (the platform's values) or by "
                + "tenant ID.");
    }
}
