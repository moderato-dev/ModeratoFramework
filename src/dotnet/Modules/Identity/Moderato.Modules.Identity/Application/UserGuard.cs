using Moderato.Modules.Identity.Contracts;
using Moderato.Results;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

// Which users a caller may change: those in reach of the permission, and nobody who may do more than the caller.
internal sealed class UserGuard(
    IRoleAssignmentStore assignments,
    KnownRoles known,
    RoleInheritance inheritance,
    RoleCatalog catalog,
    UserReach reach
)
{
    public async Task<Result<UserGuardError>> CheckAsync(
        Guid userId,
        string permission,
        CancellationToken cancellationToken)
    {
        if (await assignments.GetAsync(userId, cancellationToken) is not { } roles)
            return (UserGuardError)new UserNotFoundError(userId);

        if (await reach.GetAsync(permission, cancellationToken) is { } units)
        {
            var given = roles.Where(role => role.UnitId is not null).Select(role => role.UnitId!.Value).ToList();
            if (!given.Exists(units.Contains))
                return (UserGuardError)new UserNotFoundError(userId);

            if (await reach.GetHeldAsync(permission, cancellationToken) is { } held && !given.TrueForAll(held.Contains))
                return (UserGuardError)new UserOnOtherUnitsError(userId);
        }

        return await NotHeldAsync(roles, cancellationToken) is { Count: > 0 } missing
            ? (UserGuardError)new PermissionsNotHeldError(missing)
            : new Success();
    }

    // Each role where it is given: a role on a unit asks for its permissions on that unit.
    private async Task<IReadOnlyList<string>> NotHeldAsync(
        IReadOnlyList<(string Role, Guid? UnitId)> roles,
        CancellationToken cancellationToken)
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (role, unitId) in roles)
        {
            var given = await known.PermissionsOfAsync(role, cancellationToken);
            var isInherited = inheritance.IsInherited(role);
            missing.UnionWith(unitId is { } unit
                ? await catalog.NotHeldOnUnitAsync(given, isInherited, UnitId.From(unit), cancellationToken)
                : await catalog.NotHeldAsync(given, isInherited, cancellationToken));
        }

        return [.. missing];
    }
}
