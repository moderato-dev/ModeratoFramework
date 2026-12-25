using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Application;

// ADR-0061: a permission on users counts on the level of the role that gives it.
internal sealed class UserReach(
    IAccessResolver access,
    RoleCatalog catalog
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
}
