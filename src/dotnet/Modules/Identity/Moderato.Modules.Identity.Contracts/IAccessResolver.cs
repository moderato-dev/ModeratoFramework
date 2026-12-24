namespace Moderato.Modules.Identity.Contracts;

/// <summary>What the current user may do, on every level (ADR-0061). Loaded once per request from the roles in the
/// database, never kept across requests: a role that was taken away stops at the next request.</summary>
public interface IAccessResolver
{
    /// <summary>The access of the current user; none for an anonymous or disabled user.</summary>
    ValueTask<UserAccess> GetAsync(CancellationToken cancellationToken);
}

/// <summary>The units an app can give roles on; the app implements it (<c>ManageRoles(r => r.UseUnits&lt;T&gt;())</c>).
/// </summary>
public interface IRoleUnits
{
    /// <summary>Whether the unit exists, in the tenant of the current scope.</summary>
    ValueTask<bool> ExistsAsync(Guid unitId, CancellationToken cancellationToken);
}

/// <summary>The permissions of one user: for the whole tenant (or app) and per unit.</summary>
/// <param name="permissions">Those for the whole tenant, or the whole app.</param>
/// <param name="unitPermissions">Those given on one unit, by unit.</param>
public sealed class UserAccess(
    IEnumerable<string> permissions,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>> unitPermissions
)
{
    private readonly HashSet<string> _permissions = new(permissions, StringComparer.Ordinal);

    /// <summary>Whether the user has the permission for the whole tenant, or the whole app.</summary>
    public bool Has(string permission) => _permissions.Contains(permission);

    /// <summary>Whether the user has the permission on this unit, or for the whole tenant.</summary>
    public bool Has(string permission, Guid unitId) =>
        Has(permission) || (unitPermissions.TryGetValue(unitId, out var unit) && unit.Contains(permission));

    /// <summary>Whether the user has the permission on any level: a menu item shows.</summary>
    public bool HasOnAnyLevel(string permission) => Has(permission) || UnitsWith(permission).Count > 0;

    /// <summary>The units on which a role gives the permission. Ask <see cref="Has(string)"/> first: with the
    /// permission for the whole tenant a list needs no unit filter.</summary>
    public IReadOnlyList<Guid> UnitsWith(string permission) =>
        [.. unitPermissions.Where(unit => unit.Value.Contains(permission)).Select(unit => unit.Key).Order()];
}
