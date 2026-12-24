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
        while (true)
        {
            var revision = await store.RefreshAsync(cancellationToken).ConfigureAwait(false);
            var check = definition.Check(services, layer, scope, changes);
            if (check.IsFailure)
                return check.Error;

            if (check.Value.IsEmpty
                || await store.TrySaveAsync(revision, layer, scope, check.Value, cancellationToken)
                    .ConfigureAwait(false))
            {
                return Result.Ok();
            }
        }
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
