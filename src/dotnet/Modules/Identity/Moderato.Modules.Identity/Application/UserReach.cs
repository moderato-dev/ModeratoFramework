using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Identity.Contracts;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

// ADR-0061: a permission on users counts on the level of the role that gives it. Behind the address of a unit only the
// users of that unit and the units below it are there, also for an administrator of the whole tenant.
internal sealed class UserReach(
    IAccessResolver access,
    RoleCatalog catalog,
    IRoleAssignmentStore assignments,
    IServiceProvider services
)
{
    private UnitPath? Here => services.GetService<IUnitContext>()?.Path;

    // Null: every user of the tenant (or app); empty: nobody.
    public async Task<IReadOnlySet<Guid>?> GetAsync(string permission, CancellationToken cancellationToken)
    {
        var held = await GetHeldAsync(permission, cancellationToken);
        if (Here is not { } path)
            return held;

        var tree = (await access.GetAsync(cancellationToken)).UnitsWith(permission).Tree;
        return WithBelow(tree, path.Units[^1].Value)
            .Where(unit => held is null || held.Contains(unit))
            .ToHashSet();
    }

    // Wherever the caller has the permission, whatever the address says.
    public async Task<IReadOnlySet<Guid>?> GetHeldAsync(string permission, CancellationToken cancellationToken)
    {
        // On a unit the claim is not enough: a role for the level of the tenant only does not count below it.
        if (Here is null && catalog.IsHeld(permission))
            return null;

        var units = (await access.GetAsync(cancellationToken)).UnitsWith(permission);
        return units.IsEverywhere
            ? null
            : units.WithBelow
                .SelectMany(unit => WithBelow(units.Tree, unit))
                .Concat(units.ThisLevelOnly.Select(unit => unit.Value))
                .ToHashSet();
    }

    // For the screens: at the address of a unit, the permission must count for that unit; elsewhere, for any level.
    public async Task<bool> HasAsync(string permission, CancellationToken cancellationToken)
    {
        var reach = await GetAsync(permission, cancellationToken);
        if (reach is null)
            return true;

        return services.GetService<IUnitContext>()?.Path is { } path
            ? reach.Contains(path.Units[^1].Value.Value)
            : reach.Count > 0;
    }

    // As in the list of users: for an administrator of a unit the others do not exist.
    public async Task<bool> ContainsAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        await GetAsync(permission, cancellationToken) is not { } units
        || (await assignments.GetAsync(userId, cancellationToken) ?? [])
            .Any(role => role.UnitId is { } unit && units.Contains(unit));

    private static IEnumerable<Guid> WithBelow(UnitTree tree, UnitId unit) =>
        tree.Below(unit).Select(below => below.Id.Value).Prepend(unit.Value);
}
