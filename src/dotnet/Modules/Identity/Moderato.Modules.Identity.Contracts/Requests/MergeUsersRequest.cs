using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Requests;

/// <summary>Makes one user of two.</summary>
public sealed record MergeUsersRequest
{
    /// <summary>The user that goes: its logins and roles move, and it is retired for good.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    [Required]
    public required Guid MergedAppUserId { get; init; }
}

/// <summary>Changes the profile of a local account.</summary>
public sealed record EditUserRequest
{
    /// <summary>The name shown in the app.</summary>
    /// <example>Ada Lovelace</example>
    [Required, MaxLength(StringLengths.Default)]
    public required string DisplayName { get; init; }
}
