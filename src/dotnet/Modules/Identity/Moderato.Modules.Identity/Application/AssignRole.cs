using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

internal sealed class AssignRole(
    RoleCatalog catalog,
    IRoleAssignmentStore assignments,
    KnownRoles known,
    UserReach reach,
    IServiceProvider services,
    IAuditScopeFactory audits
)
{
    public async Task<Result<UserRolesResponse, UserNotFoundError>> GetAsync(
        AppUserId userId,
        CancellationToken cancellationToken)
    {
        if (await assignments.GetAsync(userId.Value, cancellationToken) is not { } roles
            || !await reach.ContainsAsync(userId.Value, IdentityPermissions.RoleAssignmentsRead, cancellationToken))
        {
            return new UserNotFoundError(userId.Value);
        }

        var names = (await catalog.GetAllAsync(cancellationToken)).ToDictionary(role => role.Key, role => role.Name);
        return roles.ToResponse(names);
    }

    public async Task<Result<AssignRoleError>> AssignAsync(
        AppUserId userId,
        string key,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-assigned");

        var allowed = await CheckAsync(key, unitId, cancellationToken);
        if (allowed.IsFailure)
            return allowed;

        var saved = await assignments.AssignAsync(userId.Value, key, unitId, cancellationToken);
        return saved.IsFailure ? saved.Failure : new Success();
    }

    // Whether the caller may give the role there. For the whole tenant the permission to assign is the endpoint's.
    public async Task<Result<AssignRoleError>> CheckAsync(
        string key,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        if (unitId is null && known.HasExternalRoles)
            return new ExternalRolesError();

        if (await catalog.FindAsync(key, cancellationToken) is not { } role)
            return new RoleNotFoundError(key);

        if (role.IsDisabled)
            return new RoleDisabledError(key);

        if (!role.Levels.HasFlag(unitId is null ? catalog.Level : RoleLevels.Unit))
            return new RoleLevelError(key);

        var missing = await NotHeldAsync(
            IdentityPermissions.RoleAssignmentsAssign,
            role.Permissions,
            role.IsInherited,
            unitId,
            cancellationToken);
        if (missing.Count > 0)
            return new PermissionsNotHeldError(missing);

        if (unitId is { } unit
            && (await services.GetRequiredService<IUnitTree>().GetAsync(cancellationToken))
                .Find(UnitId.From(unit)) is null)
        {
            return new UnitNotFoundError(UnitId.From(unit));
        }

        return new Success();
    }

    // Also for a role that no longer exists in code: its row can still go.
    public async Task<Result<AssignRoleError>> RemoveAsync(
        AppUserId userId,
        string key,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-removed");

        if (unitId is null && known.HasExternalRoles)
            return new ExternalRolesError();

        var role = await catalog.FindAsync(key, cancellationToken);
        var missing = await NotHeldAsync(
            IdentityPermissions.RoleAssignmentsRemove,
            role?.Permissions ?? [],
            role?.IsInherited ?? true,
            unitId,
            cancellationToken);
        if (missing.Count > 0)
            return new PermissionsNotHeldError(missing);

        var saved = await assignments.RemoveAsync(userId.Value, key, unitId, cancellationToken);
        return saved.IsFailure ? saved.Failure : new Success();
    }

    // On a unit also the permission itself: the endpoint asked it for the unit, not for the units below.
    private Task<IReadOnlyList<string>> NotHeldAsync(
        string permission,
        IReadOnlyList<string> given,
        bool isInherited,
        Guid? unitId,
        CancellationToken cancellationToken) =>
        unitId is { } unit
            ? catalog.NotHeldOnUnitAsync([permission, .. given], isInherited, UnitId.From(unit), cancellationToken)
            : catalog.NotHeldAsync(given, isInherited, cancellationToken);
}
