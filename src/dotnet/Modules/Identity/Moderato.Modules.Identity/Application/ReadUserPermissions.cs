using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

internal sealed class ReadUserPermissions(
    IUserStore users,
    IRoleAssignmentStore assignments,
    KnownRoles known,
    RoleCatalog catalog,
    RoleInheritance inheritance,
    RoleChoices choices,
    UserReach reach,
    IServiceProvider services
)
{
    public async Task<Result<UserPermissionsResponse, UserNotFoundError>> GetAsync(
        AppUserId userId,
        CancellationToken cancellationToken)
    {
        var tree = services.GetService<IUnitTree>() is { } units
            ? await units.GetAsync(cancellationToken)
            : UnitTree.Empty;
        if (await users.FindAsync(userId.Value, cancellationToken) is not { } user
            || await GivenAsync(user.Id, tree, cancellationToken) is not { } given)
        {
            return new UserNotFoundError(userId.Value);
        }

        var entries = (await catalog.GetAllAsync(cancellationToken)).ToDictionary(
            role => role.Key,
            StringComparer.Ordinal);
        var items = new List<GivenRoleItem>();
        foreach (var (role, unitId) in given)
        {
            items.Add(new GivenRoleItem
            {
                Role = role,
                Name = entries.GetValueOrDefault(role)?.Name ?? role,
                UnitId = unitId,
                UnitName = unitId is { } id ? tree.Find(UnitId.From(id))?.Name : null,
                IsDefault = entries.GetValueOrDefault(role)?.Stored is { IsDefault: true },
                IsDisabled = entries.GetValueOrDefault(role) is { IsDisabled: true },
                IsExternal = unitId is null && known.HasExternalRoles,
                CanRemove = await choices.CanRemoveAsync(role, unitId, cancellationToken),
            });
        }

        var roles = items.InOrder().ToList();
        var sources = new List<(string Permission, PermissionSourceItem Source)>();
        foreach (var role in roles)
        {
            sources.AddRange((await known.PermissionsOfAsync(role.Role, cancellationToken)).Select(
                permission => (permission, role.ToSource())));
        }

        return new UserPermissionsResponse
        {
            HasExternalRoles = known.HasExternalRoles,
            LastSignInAt = user.LastSignInAt,
            RolesSyncedAt = known.HasExternalRoles ? user.RolesSyncedAt : null,
            Roles = roles,
            AssignableRoles = await choices.GetAsync(given, cancellationToken),
            Permissions = sources.ToItems(),
        };
    }

    // Null: no such user for the caller. An administrator of a unit sees what counts there, also from a higher level.
    private async Task<IReadOnlyList<(string Role, Guid? UnitId)>?> GivenAsync(
        Guid userId,
        UnitTree tree,
        CancellationToken cancellationToken)
    {
        var given = await assignments.GetAsync(userId, cancellationToken);
        if (given is null
            || await reach.GetAsync(IdentityPermissions.RoleAssignmentsRead, cancellationToken) is not { } units)
        {
            return given;
        }

        if (!given.Any(role => role.UnitId is { } unit && units.Contains(unit)))
            return null;

        return
        [
            .. given.Where(role => role.UnitId is { } unit
                ? units.Contains(unit) || (inheritance.IsInherited(role.Role)
                    && units.Any(mine => tree.IsAtOrBelow(UnitId.From(mine), UnitId.From(unit))))
                : inheritance.IsInherited(role.Role)),
        ];
    }
}
