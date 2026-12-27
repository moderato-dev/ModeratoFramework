using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Requests;

/// <summary>Creates an own role, or replaces its name, description and permissions.</summary>
public sealed record SaveRoleRequest
{
    /// <summary>The display name; unique within the tenant.</summary>
    /// <example>Front desk</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }

    /// <summary>What the role is for.</summary>
    /// <example>Opens accounts at the counter</example>
    [MaxLength(StringLengths.Default)]
    public string? Description { get; init; }

    /// <summary>The permissions, from the app's own (<c>GET /roles/permissions</c>).</summary>
    /// <example>["banking.accounts.read"]</example>
    [Required]
    public required IReadOnlyList<string> Permissions { get; init; }
}

/// <summary>Copies a role to a new own role.</summary>
public sealed record CopyRoleRequest
{
    /// <summary>The display name of the copy; unique within the tenant.</summary>
    /// <example>Front desk Antwerp</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }
}

/// <summary>Makes a role a default role.</summary>
public sealed record MakeRoleDefaultRequest
{
    /// <summary>The number of existing users that get the role, as the administrator saw and confirmed it
    /// (<c>GET /roles/{role}/default</c>).</summary>
    /// <example>12</example>
    public required int ConfirmedUsers { get; init; }
}
