using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

// A role as the app sees it: a static one from code with what is stored about it, or an own one.
internal sealed record RoleEntry(
    string Key,
    string Name,
    IReadOnlyList<string> Permissions,
    RoleLevels Levels,
    Role? Stored
)
{
    public bool IsStatic => Stored?.Name is null;

    public bool IsDisabled => Stored is { IsDisabled: true };

    public bool IsInherited => !Levels.HasFlag(RoleLevels.ThisLevelOnly);
}

internal sealed class RoleCatalog(
    IRoleStore roles,
    IStaticRoles staticRoles,
    ManagedRoles settings,
    IServiceProvider services,
    ICurrentUser currentUser,
    IAccessResolver access,
    IOptions<PermissionOptions> permissions
)
{
    // The level of a role that is not on a unit: a user belongs to one tenant, or to the platform.
    public RoleLevels Level =>
        services.GetService<ITenantContext>()?.TenantId is null ? RoleLevels.App : RoleLevels.Tenant;

    public async Task<IReadOnlyList<RoleEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        var stored = (await roles.GetAllAsync(cancellationToken)).ToDictionary(
            role => role.Key,
            StringComparer.Ordinal);
        return
        [
            .. staticRoles.All.Where(IsVisible).Select(role => ToEntry(role, stored.GetValueOrDefault(role.Name))),
            .. stored.Values.Where(role => role.Name is not null && settings.HasOwnRoles)
                .Select(ToEntry)
                .OrderBy(role => role.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    public async Task<RoleEntry?> FindAsync(string key, CancellationToken cancellationToken)
    {
        var stored = await roles.FindAsync(key, cancellationToken);
        if (staticRoles.All.FirstOrDefault(role => role.Name == key) is { } role)
            return IsVisible(role) ? ToEntry(role, stored) : null;

        return stored?.Name is not null && settings.HasOwnRoles ? ToEntry(stored) : null;
    }

    public bool IsNameOfStaticRole(string name) =>
        staticRoles.All.Any(role => string.Equals(role.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<string> Unknown(IEnumerable<string> wanted) =>
        [.. wanted.Except(permissions.Value.Permissions, StringComparer.Ordinal)];

    public bool IsHeld(string permission) =>
        currentUser.Principal.HasPermission(permission, permissions.Value.ClaimType);

    public bool HasInheritedOwnRoles => !settings.OwnRoleLevels.HasFlag(RoleLevels.ThisLevelOnly);

    // Nobody gives more than they have. A role that counts below needs the permission below too.
    public async Task<IReadOnlyList<string>> NotHeldAsync(
        IEnumerable<string> wanted,
        bool isInherited,
        CancellationToken cancellationToken)
    {
        if (!isInherited || services.GetService<IUnitTree>() is null)
            return [.. wanted.Where(permission => !IsHeld(permission))];

        var mine = await access.GetAsync(cancellationToken);
        return [.. wanted.Where(p => !IsHeld(p) || !mine.UnitsWith(p).IsEverywhere)];
    }

    public async Task<IReadOnlyList<string>> NotHeldOnUnitAsync(
        IEnumerable<string> wanted,
        bool isInherited,
        UnitId unit,
        CancellationToken cancellationToken)
    {
        var mine = await access.GetAsync(cancellationToken);
        return [.. wanted.Where(permission => !IsHeldOnUnit(mine.UnitsWith(permission)))];

        bool IsHeldOnUnit(VisibleUnits units) =>
            units.IsEverywhere || (isInherited ? units.ContainsWithBelow(unit) : units.Contains(unit));
    }

    // A tenant never sees the roles of the platform.
    private bool IsVisible(StaticRole role) => (role.Levels & (Level | RoleLevels.Unit)) != RoleLevels.None;

    private static RoleEntry ToEntry(StaticRole role, Role? stored) =>
        new(role.Name, role.Name, role.Permissions, role.Levels, stored);

    private RoleEntry ToEntry(Role role) =>
        new(role.Key, role.Name!, role.Permissions, settings.OwnRoleLevels, role);
}
