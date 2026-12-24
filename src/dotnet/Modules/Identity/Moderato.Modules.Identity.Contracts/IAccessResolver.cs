using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>What the current user may do, on every level (ADR-0061). Loaded once per request from the roles in the
/// database, never kept across requests: a role that was taken away stops at the next request.</summary>
public interface IAccessResolver
{
    /// <summary>The access of the current user; none for an anonymous or disabled user.</summary>
    ValueTask<UserAccess> GetAsync(CancellationToken cancellationToken);
}

/// <summary>One role a user has.</summary>
/// <param name="Permissions">What it gives.</param>
/// <param name="UnitId">The unit it is given on; <see langword="null"/>: the whole tenant, or the whole app.</param>
/// <param name="IsInherited">Whether it also counts for the units below.</param>
public sealed record RoleGrant(IReadOnlyList<string> Permissions, UnitId? UnitId, bool IsInherited = true);

/// <summary>The permissions of one user: for the whole tenant (or app) and per unit.</summary>
/// <param name="grants">The roles of the user.</param>
/// <param name="units">The units of the tenant (or app).</param>
public sealed class UserAccess(
    IReadOnlyCollection<RoleGrant> grants,
    UnitTree units
)
{
    /// <summary>Whether the user has the permission for the tenant itself, or the app.</summary>
    public bool Has(string permission) => GrantsOf(permission).Any(grant => grant.UnitId is null);

    /// <summary>Whether the user has the permission on this unit: given there, on a unit above it, or for the whole
    /// tenant. Creating a unit is a permission on the unit above it: ask it here with that unit.</summary>
    public bool Has(string permission, UnitId unitId) => UnitsWith(permission).Contains(unitId);

    /// <summary>Whether the user has the permission on any level: a menu item shows.</summary>
    public bool HasOnAnyLevel(string permission) => Has(permission) || !UnitsWith(permission).IsNone;

    /// <summary>Where the user has the permission: the filter of a list over units.</summary>
    public VisibleUnits UnitsWith(string permission)
    {
        var found = GrantsOf(permission).ToList();
        return found.Any(grant => grant is { UnitId: null, IsInherited: true })
            ? VisibleUnits.Everywhere(units)
            : VisibleUnits.Of(units, UnitsOf(found, isInherited: true), UnitsOf(found, isInherited: false));
    }

    private static IEnumerable<UnitId> UnitsOf(List<RoleGrant> found, bool isInherited) =>
        found.Where(grant => grant.UnitId is not null && grant.IsInherited == isInherited)
            .Select(grant => grant.UnitId!.Value);

    private IEnumerable<RoleGrant> GrantsOf(string permission) =>
        grants.Where(grant => grant.Permissions.Contains(permission, StringComparer.Ordinal));
}
