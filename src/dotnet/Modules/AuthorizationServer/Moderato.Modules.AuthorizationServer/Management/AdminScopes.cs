using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.AuthorizationServer.Management;

// What the caller of an endpoint may see: the own account, the own tenant or, for a platform operator, everything.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class AdminScopes(
    ICurrentUser currentUser,
    IServiceProvider services
)
{
    private TenantId Tenant => services.GetRequiredService<ITenantContext>().TenantId
        ?? throw new InvalidOperationException("The request has no tenant.");

    private AppUserId User => AppUserId.Parse(currentUser.UserId!, null);

    public static bool HasTenants(IServiceProvider services) =>
        services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(TenantContextAccessor));

    public ConnectionScope ConnectionsOf(ManagedReach reach) => reach switch
    {
        ManagedReach.Platform => ConnectionScope.Platform,
        ManagedReach.Tenant => ConnectionScope.OfTenant(Tenant),
        _ => ConnectionScope.OfUser(User),
    };

    public PersonalKeyScope PersonalKeysOf(ManagedReach reach) => reach switch
    {
        ManagedReach.Platform => PersonalKeyScope.Platform,
        ManagedReach.Tenant => PersonalKeyScope.OfTenant(Tenant),
        _ => PersonalKeyScope.OfUser(User),
    };

    public static SettingLayer SettingsOf(ManagedReach reach) =>
        reach == ManagedReach.Platform ? SettingLayer.Platform : SettingLayer.Tenant;
}

internal enum ManagedReach
{
    OwnAccount,
    Tenant,
    Platform,
}
