using System.Linq.Expressions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

internal sealed class SettingInspector(
    IServiceProvider services,
    IEnumerable<SettingsDefinition> definitions,
    ITenantContext? tenantContext
) : ISettingInspector
{
    public SettingState<TValue> Inspect<TSettings, TValue>(Expression<Func<TSettings, TValue>> setting)
        where TSettings : class, new()
    {
        var definition = definitions.OfType<SettingsDefinition<TSettings>>().SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"{typeof(TSettings).Name} is not a settings class: define it with AddSettings in its module.");
        var tenantId = tenantContext?.TenantId;
        var resolved = definition.Resolve(
            services,
            tenantId?.ToString() ?? ISettingValueSource.PlatformScope,
            SettingProperty.NameOf(setting));
        var ownLayer = tenantId is null ? SettingLayer.Platform : SettingLayer.Tenant;
        return new SettingState<TValue>
        {
            Value = (TValue)resolved.Value!,
            SetIn = resolved.SetIn,
            LockedBy = resolved.LockedBy,
            IsLocked = resolved.LockedBy < ownLayer,
            Limit = resolved.Limit,
        };
    }
}
