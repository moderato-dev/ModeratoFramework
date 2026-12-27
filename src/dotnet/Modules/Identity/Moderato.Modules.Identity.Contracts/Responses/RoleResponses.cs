namespace Moderato.Modules.Identity.Contracts.Responses;

/// <summary>The roles of the tenant, or of the platform.</summary>
public sealed record RoleListResponse
{
    /// <summary>Whether own roles can be made here; <see langword="false"/>: static roles only.</summary>
    /// <example>true</example>
    public required bool HasOwnRoles { get; init; }

    /// <summary>The roles: static ones first, then own ones, by name.</summary>
    public required IReadOnlyList<RoleResponse> Roles { get; init; }
}

/// <summary>A role.</summary>
public sealed record RoleResponse
{
    /// <summary>The key; never changes. The name in code of a static role, an ID for an own role.</summary>
    /// <example>teller</example>
    public required string Role { get; init; }

    /// <summary>The display name; for a static role its key.</summary>
    /// <example>teller</example>
    public required string Name { get; init; }

    /// <summary>What the role is for.</summary>
    /// <example>Opens accounts at the counter</example>
    public string? Description { get; init; }

    /// <summary>The permissions, sorted.</summary>
    /// <example>["banking.accounts.read"]</example>
    public required IReadOnlyList<string> Permissions { get; init; }

    /// <summary>Whether the role comes from code: it can be switched off and copied, not changed.</summary>
    /// <example>true</example>
    public required bool IsStatic { get; init; }

    /// <summary>Whether the role is switched off: it grants nothing.</summary>
    /// <example>false</example>
    public required bool IsDisabled { get; init; }

    /// <summary>Whether every new user gets the role.</summary>
    /// <example>false</example>
    public required bool IsDefault { get; init; }

    /// <summary>Whether it can be given for the whole tenant (the whole app outside a tenant).</summary>
    /// <example>true</example>
    public required bool IsAssignable { get; init; }

    /// <summary>Whether it can be given on one unit.</summary>
    /// <example>false</example>
    public required bool IsAssignableToUnits { get; init; }

    /// <summary>Whether it also counts for the units below the level it is given on.</summary>
    /// <example>true</example>
    public required bool IsInherited { get; init; }

    /// <summary>How many users have it, on any level.</summary>
    /// <example>12</example>
    public required int Users { get; init; }

    /// <summary>The version: the <c>ETag</c>, and the <c>If-Match</c> of a change.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}

/// <summary>What making a role default would do.</summary>
public sealed record DefaultRolePreviewResponse
{
    /// <summary>The number of existing users that get the role.</summary>
    /// <example>12</example>
    public required int Users { get; init; }
}

/// <summary>The permissions a role can have.</summary>
public sealed record PermissionListResponse
{
    /// <summary>The permissions of the app, sorted.</summary>
    public required IReadOnlyList<PermissionItem> Permissions { get; init; }
}

/// <summary>A permission of the app.</summary>
public sealed record PermissionItem
{
    /// <summary>The permission.</summary>
    /// <example>banking.accounts.open</example>
    public required string Permission { get; init; }

    /// <summary>Whether the signed-in user has it, and so may put it in a role.</summary>
    /// <example>true</example>
    public required bool IsHeld { get; init; }
}

/// <summary>The roles given to a user.</summary>
public sealed record UserRolesResponse
{
    /// <summary>The roles, by key; one on several units appears once per unit.</summary>
    public required IReadOnlyList<UserRoleItem> Roles { get; init; }
}

/// <summary>One role given to a user.</summary>
public sealed record UserRoleItem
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
}
