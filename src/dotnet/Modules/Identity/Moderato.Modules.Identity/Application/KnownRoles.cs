using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Application;

// The roles in code and configuration: of the app users (AddModeratoIdentity), else of the local accounts, whose roles
// are claims and stand in the BFF's configuration.
internal sealed class KnownRoles(
    IServiceProvider services
)
{
    public bool HasRoleClaims { get; } = services.GetService<IStaticRoles>() is null;

    // The roles for the whole tenant (or app) come from outside the app at every sign-in or refresh.
    public bool HasExternalRoles => services.GetService<IRoleSource>() is not (null or DatabaseRoleSource);

    // Only an app that manages roles says on which levels: elsewhere a role counts wherever its user is.
    public IReadOnlyList<StaticRole> All => field ??=
    [
        .. (services.GetService<IStaticRoles>()?.All ?? OfLocalAccounts()).Select(role =>
            role.Levels == RoleLevels.None ? role with { Levels = RoleLevels.App | RoleLevels.Tenant } : role),
    ];

    public async ValueTask<IReadOnlyList<string>> PermissionsOfAsync(
        string role,
        CancellationToken cancellationToken) =>
        HasRoleClaims
            ? All.FirstOrDefault(known => known.Name == role)?.Permissions ?? []
            : await services.GetRequiredService<IRolePermissions>().GetAsync([role], cancellationToken);

    private IEnumerable<StaticRole> OfLocalAccounts() =>
        services.GetRequiredService<IOptionsMonitor<BffOptions>>().CurrentValue.RolePermissions
            .OrderBy(role => role.Key, StringComparer.Ordinal)
            .Select(role => new StaticRole(
                role.Key,
                RoleLevels.None,
                [.. role.Value.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]));
}
