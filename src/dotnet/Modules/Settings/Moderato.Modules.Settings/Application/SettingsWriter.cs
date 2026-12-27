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
        var scope = ScopeOf(layer);
        var definition = await AuthorizedAsync<TSettings>(layer).ConfigureAwait(false);
        var changes = new SettingChanges<TSettings>();
        change(changes);
        while (true)
        {
            var revision = await store.RefreshAsync(cancellationToken).ConfigureAwait(false);
            var check = definition.Check(services, layer, scope, changes);
            if (check.IsFailure)
                return check.Failure;

            var toCorrect = TenantsToCorrect(definition, layer, check.Value);
            var undecided = toCorrect.Where(tenants => HasNewLimit(check.Value, tenants.Key)
                    && !check.Value.Corrections.ContainsKey(tenants.Key))
                .ToList();
            if (undecided.Count > 0)
                return new ChangeSettingsError(new SettingsErrors.CorrectionRequired(Count(undecided)));

            var update = check.Value with
            {
                Corrections = check.Value.Corrections.Where(correction => toCorrect.ContainsKey(correction.Key))
                    .ToDictionary(StringComparer.Ordinal),
            };
            if (update.IsEmpty)
                return Result.Ok();

            if (await store.TrySaveAsync(revision, layer, scope, update, cancellationToken).ConfigureAwait(false))
            {
                await store.TryRefreshAsync(cancellationToken).ConfigureAwait(false);
                return Result.Ok();
            }
        }
    }

    public async Task<Result<int, ChangeSettingsError>> CountTenantsToCorrectAsync<TSettings>(
        Action<SettingChanges<TSettings>> change,
        CancellationToken cancellationToken)
        where TSettings : class, new()
    {
        ArgumentNullException.ThrowIfNull(change);
        var definition = await AuthorizedAsync<TSettings>(SettingLayer.Platform).ConfigureAwait(false);
        var changes = new SettingChanges<TSettings>();
        change(changes);
        await store.RefreshAsync(cancellationToken).ConfigureAwait(false);
        var check = definition.Check(services, SettingLayer.Platform, ScopeOf(SettingLayer.Platform), changes);
        if (check.IsFailure)
            return check.Failure;

        return Count(TenantsToCorrect(definition, SettingLayer.Platform, check.Value));
    }

    // With the limit as it was, the correction was chosen before: the job may still have to run.
    private bool HasNewLimit(SettingsUpdate update, string key) =>
        !string.Equals(update.Limits[key]?.Limit, store.FindPlatformLimit(key), StringComparison.Ordinal);

    private Dictionary<string, List<string>> TenantsToCorrect(
        SettingsDefinition definition,
        SettingLayer layer,
        SettingsUpdate update)
    {
        if (layer != SettingLayer.Platform)
            return [];

        return definition.Settings.Where(setting => update.Limits.ContainsKey(setting.Key))
            .Select(setting => (setting.Key, Tenants: store.FindAll(setting.Key)
                .Where(value => value.Layer == SettingLayer.Tenant
                    && !setting.Fits(value.Json, update.Limits[setting.Key]?.Limit))
                .Select(value => value.Scope)
                .ToList()))
            .Where(setting => setting.Tenants.Count > 0)
            .ToDictionary(setting => setting.Key, setting => setting.Tenants, StringComparer.Ordinal);
    }

    private static int Count(IEnumerable<KeyValuePair<string, List<string>>> tenants) =>
        tenants.SelectMany(setting => setting.Value).Distinct(StringComparer.Ordinal).Count();

    private async Task<SettingsDefinition<TSettings>> AuthorizedAsync<TSettings>(SettingLayer layer)
        where TSettings : class, new()
    {
        var definition = definitions.OfType<SettingsDefinition<TSettings>>().SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"{typeof(TSettings).Name} is not a settings class: define it with AddSettings in its module.");
        await AuthorizeAsync(definition.PermissionFor(layer)).ConfigureAwait(false);
        return definition;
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
