using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>Disables or enables several users.</summary>
public sealed record SwitchUsersRequest
{
    /// <summary>The app user IDs; at most one full page of a list.</summary>
    /// <example>["0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47"]</example>
    [Required, MinLength(1), MaxLength(PageRequest.MaxPageSize)]
    public required IReadOnlyList<Guid> AppUserIds { get; init; }
}

/// <summary>What happened: every user that is not refused is now disabled, or enabled.</summary>
public sealed record SwitchUsersResponse
{
    /// <summary>The users that stay as they were; empty: all of them changed.</summary>
    public required IReadOnlyList<RefusedUser> Refused { get; init; }
}

/// <summary>A user that stays as it was.</summary>
public sealed record RefusedUser
{
    /// <summary>The app user ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required Guid AppUserId { get; init; }

    /// <summary>The error code.</summary>
    /// <example>identity.last-tenant-admin</example>
    public required string Code { get; init; }

    /// <summary>Why, in the language of the caller.</summary>
    /// <example>This is the last tenant admin. Make somebody else tenant admin first.</example>
    public required string Detail { get; init; }
}
