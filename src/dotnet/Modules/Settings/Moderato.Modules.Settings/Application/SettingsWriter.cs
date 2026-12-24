using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Application;

internal sealed class SettingsWriter(
    IServiceProvider services,
    IEnumerable<SettingsDefinition> definitions,
    ISettingValueStore store,
    ITenantContext? tenantContext
) : ISettingsWriter
{
    public async Task<Result<ChangeSettingsError>> ChangeAsync<TSettings>(
        SettingLayer layer,
        Action<SettingChanges<TSettings>> change,
        CancellationToken cancellationToken)
        where TSettings : class, new()
    {
        ArgumentNullException.ThrowIfNull(change);
        var definition = definitions.OfType<SettingsDefinition<TSettings>>().SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"{typeof(TSettings).Name} is not a settings class: define it with AddSettings in its module.");
        var scope = ScopeOf(layer);
        await AuthorizeAsync(definition.PermissionFor(layer)).ConfigureAwait(false);

        var changes = new SettingChanges<TSettings>();
        change(changes);
        var values = changes.All.ToDictionary(
            c => Definition(definition, c.Property, layer).Key,
            c => c.IsReset ? null : Definition(definition, c.Property, layer).Write(c.Value),
            StringComparer.Ordinal);
        if (values.Count == 0)
            return Result.Ok();

        // The scope of the platform layer is the default options name, that of a tenant its ID.
        var validation = definition.Validate(services, scope, changes);
        if (validation.Failed)
            return new ChangeSettingsError(new SettingsErrors.Invalid(validation.FailureMessage));

        await store.SaveAsync(layer, scope, values, cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }

    private static SettingDefinition Definition(SettingsDefinition definition, string property, SettingLayer layer)
    {
        var setting = definition.Settings.FirstOrDefault(s => s.Property == property)
            ?? throw new InvalidOperationException($"'{definition.Section}' has no setting '{property}'.");
        return setting.Layers.Contains(layer)
            ? setting
            : throw new InvalidOperationException($"'{setting.Key}' may not be set in the {layer} layer.");
    }

    private string ScopeOf(SettingLayer layer) => (layer, tenantContext?.TenantId) switch
    {
        (SettingLayer.Platform, null) => ISettingValueSource.PlatformScope,
        (SettingLayer.Platform, _) => throw new InvalidOperationException(
            "Platform settings are changed outside a tenant: add .SkipTenantResolution() to the endpoint."),
        (SettingLayer.Tenant, { } tenantId) => tenantId.ToString(),
        (SettingLayer.Tenant, null) => throw new InvalidOperationException(
            "No tenant: the tenant layer is changed in the scope of a tenant."),
        _ => throw new InvalidOperationException($"Nothing can be stored in the {layer} layer."),
    };

    private async Task AuthorizeAsync(string permission)
    {
        var user = services.GetRequiredService<ICurrentUser>().Principal;
        var result = await services.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(user, permission)
            .ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new UnauthorizedAccessException(
                $"Changing these settings needs the permission '{permission}': require it on the endpoint too.");
        }
    }
}
