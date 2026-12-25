using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

internal sealed class ManageUsers(
    IUserStore users,
    IRoleAssignmentStore assignments,
    IRolePermissions permissions,
    RoleInheritance inheritance,
    RoleCatalog catalog
)
{
    public Task<Result<SwitchUserError>> DisableAsync(AppUserId userId, CancellationToken cancellationToken) =>
        SwitchAsync(userId.Value, isEnabled: false, cancellationToken);

    public Task<Result<SwitchUserError>> EnableAsync(AppUserId userId, CancellationToken cancellationToken) =>
        SwitchAsync(userId.Value, isEnabled: true, cancellationToken);

    // As with roles: nobody decides over permissions that they do not have themselves.
    private async Task<Result<SwitchUserError>> SwitchAsync(
        Guid userId,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        if (await users.IsEnabledAsync(userId, cancellationToken) is not { } current
            || await assignments.GetAsync(userId, cancellationToken) is not { } roles)
        {
            return (SwitchUserError)new UserNotFoundError(userId);
        }

        if (await NotHeldAsync(roles, cancellationToken) is { Count: > 0 } missing)
            return (SwitchUserError)new PermissionsNotHeldError(missing);

        // Blocking again is a retry: ending the tokens of the user may have failed.
        if (isEnabled && current)
            return new Success();

        var saved = await users.SetEnabledAsync(userId, isEnabled, cancellationToken);
        return saved.IsFailure ? (SwitchUserError)saved.Error : new Success();
    }

    // Each role where it is given: a role on a unit asks for its permissions on that unit.
    private async Task<IReadOnlyList<string>> NotHeldAsync(
        IReadOnlyList<(string Role, Guid? UnitId)> roles,
        CancellationToken cancellationToken)
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (role, unitId) in roles)
        {
            var given = await permissions.GetAsync([role], cancellationToken);
            var isInherited = inheritance.IsInherited(role);
            missing.UnionWith(unitId is { } unit
                ? await catalog.NotHeldOnUnitAsync(given, isInherited, UnitId.From(unit), cancellationToken)
                : await catalog.NotHeldAsync(given, isInherited, cancellationToken));
        }

        return [.. missing];
    }
}
