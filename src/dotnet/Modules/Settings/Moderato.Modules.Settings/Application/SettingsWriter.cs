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
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        var secrets = new Dictionary<string, SecretValue?>(StringComparer.Ordinal);
        foreach (var c in changes.All)
        {
            var setting = Definition(definition, c.Property, layer);
            var value = c.Value;
            if (setting.IsSecret)
            {
                // The new version makes a replaced secret a change: audited, and seen by every instance.
                var name = setting.SecretNameIn(layer, scope);
                secrets.Add(name, c.Value as SecretValue);
                value = new SecretReference(name, Guid.CreateVersion7().ToString());
            }

            values.Add(setting.Key, c.IsReset ? null : setting.Write(value));
        }

        if (values.Count == 0)
            return Result.Ok();

        // The scope of the platform layer is the default options name, that of a tenant its ID.
        var validation = definition.Validate(services, scope, changes);
        if (validation.Failed)
            return new ChangeSettingsError(new SettingsErrors.Invalid(validation.FailureMessage));

        await store.SaveAsync(layer, scope, values, secrets, cancellationToken).ConfigureAwait(false);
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
