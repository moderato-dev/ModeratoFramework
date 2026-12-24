using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

// The layers an admin changes at run time. After every Configure, so the app's own Configure<T> stays a default. The
// name of the options is the tenant: IOptionsMonitor then caches per tenant.
internal sealed class StoredSettings<TSettings>(
    SettingsDefinition<TSettings> definition,
    ISettingValueSource? source
) : IPostConfigureOptions<TSettings>
    where TSettings : class, new()
{
    public void PostConfigure(string? name, TSettings options)
    {
        var tenant = TenantOf(name);
        if (source is null)
            return;

        Apply(options, source, SettingLayer.Platform, ISettingValueSource.PlatformScope);
        if (tenant is { } tenantId)
            Apply(options, source, SettingLayer.Tenant, tenantId.ToString());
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

    private void Apply(TSettings options, ISettingValueSource values, SettingLayer layer, string scope)
    {
        foreach (var setting in definition.Settings.Where(setting => setting.Layers.Contains(layer)))
        {
            if (values.Find(layer, scope, setting.Key) is { } json)
                setting.SetStored(options, json);
        }
    }
}
