namespace Moderato.Modules.Identity.Contracts.Responses;

/// <summary>What a user may do and why: the roles, on which level, and what each gives. A caller with the permission on
/// units only gets what counts there.</summary>
public sealed record UserPermissionsResponse
{
    /// <summary>Whether the roles for the whole tenant (or app) come from outside the app, such as an identity
    /// provider: they are read-only here.</summary>
    /// <example>false</example>
    public required bool HasExternalRoles { get; init; }

    /// <summary>The last sign-in; empty: never.</summary>
    /// <example>2026-12-24T09:30:00+00:00</example>
    public DateTimeOffset? LastSignInAt { get; init; }

    /// <summary>With external roles: when they were last taken over, a minute exact; empty: not yet.</summary>
    /// <example>2026-12-24T09:30:00+00:00</example>
    public DateTimeOffset? RolesSyncedAt { get; init; }

    /// <summary>The roles, by name; one on several units appears once per unit.</summary>
    public required IReadOnlyList<GivenRoleItem> Roles { get; init; }

    /// <summary>The roles the caller may give to this user.</summary>
    public required IReadOnlyList<AssignableRoleItem> AssignableRoles { get; init; }

    /// <summary>Everything the user may do, by permission.</summary>
    public required IReadOnlyList<UserPermissionItem> Permissions { get; init; }
}

/// <summary>A role of a user, and what the caller may do with it.</summary>
public sealed record GivenRoleItem
{
    /// <summary>The key of the role.</summary>
    /// <example>teller</example>
    public required string Role { get; init; }

    /// <summary>The display name.</summary>
    /// <example>teller</example>
    public required string Name { get; init; }

    /// <summary>The unit it is given on; empty: the whole tenant (the whole app outside a tenant).</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public Guid? UnitId { get; init; }

    /// <summary>The name of that unit.</summary>
    /// <example>Antwerp</example>
    public string? UnitName { get; init; }

    /// <summary>Whether every new user gets the role.</summary>
    /// <example>false</example>
    public required bool IsDefault { get; init; }

    /// <summary>Whether the role is switched off: it gives nothing.</summary>
    /// <example>false</example>
    public required bool IsDisabled { get; init; }

    /// <summary>Whether it comes from outside the app.</summary>
    /// <example>false</example>
    public required bool IsExternal { get; init; }

    /// <summary>Whether the caller may take it away.</summary>
    /// <example>true</example>
    public required bool CanRemove { get; init; }
}

/// <summary>A role the caller may give.</summary>
public sealed record AssignableRoleItem
{
    /// <summary>The key of the role.</summary>
    /// <example>teller</example>
    public required string Role { get; init; }

    /// <summary>The display name.</summary>
    /// <example>teller</example>
    public required string Name { get; init; }

    /// <summary>For the whole tenant (the whole app outside a tenant); <see langword="false"/> when the user has it
    /// already.</summary>
    /// <example>true</example>
    public required bool IsAssignable { get; init; }

    /// <summary>On a unit: <c>GET /roles/{role}/units</c> says which.</summary>
    /// <example>false</example>
    public required bool IsAssignableToUnits { get; init; }
}

/// <summary>A permission of a user.</summary>
public sealed record UserPermissionItem
{
    /// <summary>The permission.</summary>
    /// <example>banking.accounts.open</example>
    public required string Permission { get; init; }

    /// <summary>The roles that give it.</summary>
    public required IReadOnlyList<PermissionSourceItem> Sources { get; init; }
}

/// <summary>Where a permission comes from.</summary>
public sealed record PermissionSourceItem
{
    /// <summary>The key of the role.</summary>
    /// <example>teller</example>
    public required string Role { get; init; }

    /// <summary>The display name of the role.</summary>
    /// <example>teller</example>
    public required string RoleName { get; init; }

    /// <summary>The unit the role is given on; empty: the whole tenant (the whole app outside a tenant).</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public Guid? UnitId { get; init; }

    /// <summary>The name of that unit.</summary>
    /// <example>Antwerp</example>
    public string? UnitName { get; init; }

    /// <summary>Whether the role comes from outside the app.</summary>
    /// <example>false</example>
    public required bool IsExternal { get; init; }
}

/// <summary>Units on which the caller may give a role, by name; search when there are more.</summary>
public sealed record AssignableUnitsResponse
{
    /// <summary>The first units that match.</summary>
    public required IReadOnlyList<AssignableUnitItem> Items { get; init; }

    /// <summary>Whether more units match.</summary>
    /// <example>false</example>
    public required bool HasMore { get; init; }
}

/// <summary>A unit to choose.</summary>
public sealed record AssignableUnitItem
{
    /// <summary>The unit ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required Guid UnitId { get; init; }

    /// <summary>The name.</summary>
    /// <example>Antwerp</example>
    public required string Name { get; init; }

    /// <summary>The names of the units above it, highest first.</summary>
    /// <example>["Belgium"]</example>
    public required IReadOnlyList<string> Above { get; init; }
}
