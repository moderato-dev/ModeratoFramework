using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>The body of <c>QUERY /users</c>: the users of the caller's tenant (without a tenant: of the platform or the
/// app), by name.</summary>
public sealed record UsersQuery : PageRequest
{
    /// <summary>Part of the display name.</summary>
    /// <example>ada</example>
    [MaxLength(StringLengths.Default)]
    public string? Search { get; init; }

    /// <summary>Only users who can sign in, or only disabled ones; empty: both.</summary>
    /// <example>true</example>
    public bool? IsEnabled { get; init; }
}

/// <summary>A user in a list.</summary>
public sealed record UserListItem
{
    /// <summary>The app user ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required Guid AppUserId { get; init; }

    /// <summary>The name shown in the app.</summary>
    /// <example>Ada Lovelace</example>
    public required string DisplayName { get; init; }

    /// <summary>Whether the user can sign in.</summary>
    /// <example>true</example>
    public required bool IsEnabled { get; init; }
}
