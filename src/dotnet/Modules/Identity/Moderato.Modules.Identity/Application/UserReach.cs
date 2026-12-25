using Moderato.Modules.Identity.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units;

namespace Moderato.Modules.Identity.Application;

// ADR-0061: a permission on users counts on the level of the role that gives it.
internal sealed class UserReach(
    IAccessResolver access,
    RoleCatalog catalog,
    IServiceProvider services
)
{
    // Null: every user of the tenant (or app); empty: nobody.
    public async Task<IReadOnlySet<Guid>?> GetAsync(string permission, CancellationToken cancellationToken)
    {
        if (catalog.IsHeld(permission))
            return null;

        var units = (await access.GetAsync(cancellationToken)).UnitsWith(permission);
        if (units.IsEverywhere)
            return null;

        return units.WithBelow
            .SelectMany(unit => units.Tree.Below(unit).Select(below => below.Id).Prepend(unit))
            .Concat(units.ThisLevelOnly)
            .Select(unit => unit.Value)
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
}
