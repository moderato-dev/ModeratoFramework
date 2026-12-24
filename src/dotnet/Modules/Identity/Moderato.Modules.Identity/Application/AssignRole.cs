using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class AssignRole(
    RoleCatalog catalog,
    IRoleAssignmentStore assignments,
    IServiceProvider services
)
{
    public async Task<Result<UserRolesResponse, UserNotFoundError>> GetAsync(
        AppUserId userId,
        CancellationToken cancellationToken)
    {
        if (await assignments.GetAsync(userId.Value, cancellationToken) is not { } roles)
            return new UserNotFoundError(userId.Value);

        var names = (await catalog.GetAllAsync(cancellationToken)).ToDictionary(role => role.Key, role => role.Name);
        return roles.ToResponse(names);
    }

    public async Task<Result<AssignRoleError>> AssignAsync(
        AppUserId userId,
        string key,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        if (await catalog.FindAsync(key, cancellationToken) is not { } role)
            return (AssignRoleError)new RoleNotFoundError(key);

        if (role.IsDisabled)
            return (AssignRoleError)new RoleDisabledError(key);

        if (!role.Levels.HasFlag(unitId is null ? catalog.Level : RoleLevels.Unit))
            return (AssignRoleError)new RoleLevelError(key);

        if (catalog.NotHeld(role.Permissions) is { Count: > 0 } missing)
            return (AssignRoleError)new PermissionsNotHeldError(missing);

        if (unitId is { } unit
            && !await services.GetRequiredService<IRoleUnits>().ExistsAsync(unit, cancellationToken))
        {
            return (AssignRoleError)new UnitNotFoundError(unit);
        }

        var saved = await assignments.AssignAsync(userId.Value, key, unitId, cancellationToken);
        return saved.IsFailure ? (AssignRoleError)saved.Error : new Success();
    }

    // Also for a role that no longer exists in code: its row can still go.
    public async Task<Result<AssignRoleError>> RemoveAsync(
        AppUserId userId,
        string key,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        var role = await catalog.FindAsync(key, cancellationToken);
        if (role is not null && catalog.NotHeld(role.Permissions) is { Count: > 0 } missing)
            return (AssignRoleError)new PermissionsNotHeldError(missing);

        var saved = await assignments.RemoveAsync(userId.Value, key, unitId, cancellationToken);
        return saved.IsFailure ? (AssignRoleError)saved.Error : new Success();
    }
}
