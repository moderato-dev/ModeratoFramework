using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

// What the caller may give and take away, for a screen that offers nothing else. AssignRole decides.
internal sealed class RoleChoices(
    RoleCatalog catalog,
    KnownRoles known,
    RoleInheritance inheritance,
    IAccessResolver access,
    UserAdministration administration,
    IServiceProvider services
)
{
    private const int MaxUnits = 20;

    public async Task<bool> CanRemoveAsync(string role, Guid? unitId, CancellationToken cancellationToken)
    {
        if (!administration.CanManageRoles || (unitId is null && known.HasExternalRoles))
            return false;

        var given = (await catalog.FindAsync(role, cancellationToken))?.Permissions ?? [];
        return (await NotHeldAsync(
            IdentityPermissions.RoleAssignmentsRemove,
            given,
            inheritance.IsInherited(role),
            unitId,
            cancellationToken)).Count == 0;
    }

    public async Task<IReadOnlyList<AssignableRoleItem>> GetAsync(
        IReadOnlyList<(string Role, Guid? UnitId)> given,
        CancellationToken cancellationToken)
    {
        if (!administration.CanManageRoles)
            return [];

        var items = new List<AssignableRoleItem>();
        foreach (var role in (await catalog.GetAllAsync(cancellationToken)).Where(role => !role.IsDisabled))
        {
            var item = new AssignableRoleItem
            {
                Role = role.Key,
                Name = role.Name,
                IsAssignable = !known.HasExternalRoles && role.Levels.HasFlag(catalog.Level)
                    && !given.Contains((role.Key, null))
                    && (await NotHeldAsync(role, unitId: null, cancellationToken)).Count == 0,
                IsAssignableToUnits = await UnitsAsync(role, search: null, cancellationToken)
                    .AnyAsync(cancellationToken),
            };
            if (item.IsAssignable || item.IsAssignableToUnits)
                items.Add(item);
        }

        return items;
    }

    public async Task<Result<AssignableUnitsResponse, RoleNotFoundError>> GetUnitsAsync(
        string key,
        string? search,
        CancellationToken cancellationToken)
    {
        if (await catalog.FindAsync(key, cancellationToken) is not { } role)
            return new RoleNotFoundError(key);

        var units = await UnitsAsync(role, search?.Trim(), cancellationToken)
            .Take(MaxUnits + 1)
            .ToListAsync(cancellationToken);
        return new AssignableUnitsResponse
        {
            Items = [.. units.Take(MaxUnits)],
            HasMore = units.Count > MaxUnits,
        };
    }

    private async IAsyncEnumerable<AssignableUnitItem> UnitsAsync(
        RoleEntry role,
        string? search,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (role.IsDisabled || !role.Levels.HasFlag(RoleLevels.Unit)
            || services.GetService<IUnitTree>() is not { } stored)
        {
            yield break;
        }

        var tree = await stored.GetAsync(cancellationToken);
        var mine = await access.GetAsync(cancellationToken);
        string[] needed = [IdentityPermissions.RoleAssignmentsAssign, .. role.Permissions];
        var allowed = needed.Select(mine.UnitsWith).ToList();
        if (allowed.Exists(units => units.IsNone))
            yield break;

        var found = tree.Units
            .Where(unit => string.IsNullOrEmpty(search)
                || unit.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(unit => unit.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(unit => unit.Id.Value);
        foreach (var unit in found)
        {
            if (tree.IsArchived(unit.Id)
                || !allowed.TrueForAll(units => role.IsInherited
                    ? units.ContainsWithBelow(unit.Id)
                    : units.Contains(unit.Id)))
            {
                continue;
            }

            yield return new AssignableUnitItem
            {
                UnitId = unit.Id.Value,
                Name = unit.Name,
                Above = [.. tree.WithAbove(unit.Id).Skip(1).Reverse().Select(higher => higher.Name)],
            };
        }
    }

    private Task<IReadOnlyList<string>> NotHeldAsync(
        RoleEntry role,
        Guid? unitId,
        CancellationToken cancellationToken) =>
        NotHeldAsync(
            IdentityPermissions.RoleAssignmentsAssign,
            role.Permissions,
            role.IsInherited,
            unitId,
            cancellationToken);

    // For the whole tenant the permission itself is the endpoint's: a role for this level only is enough.
    private async Task<IReadOnlyList<string>> NotHeldAsync(
        string permission,
        IReadOnlyList<string> given,
        bool isInherited,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        if (unitId is { } unit)
        {
            return await catalog.NotHeldOnUnitAsync(
                [permission, .. given],
                isInherited,
                UnitId.From(unit),
                cancellationToken);
        }

        return catalog.IsHeld(permission)
            ? await catalog.NotHeldAsync(given, isInherited, cancellationToken)
            : [permission];
    }
}
