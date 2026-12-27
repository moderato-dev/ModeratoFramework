using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Requests;

/// <summary>Replaces the profile of the signed-in user.</summary>
public sealed record SaveOwnProfileRequest
{
    /// <summary>The name shown in the app; the same as now when it comes from the identity provider.</summary>
    /// <example>Ada Lovelace</example>
    [Required, MaxLength(StringLengths.Default)]
    public required string Name { get; init; }

    /// <summary>One of the languages of the app; empty: the browser's.</summary>
    /// <example>nl</example>
    [MaxLength(StringLengths.Code)]
    public string? Language { get; init; }

    /// <summary>An IANA time zone; empty: not chosen.</summary>
    /// <example>Europe/Brussels</example>
    [MaxLength(StringLengths.Code)]
    public string? TimeZone { get; init; }

    /// <summary>The values of the app's own fields by key; a field that is left out becomes empty.</summary>
    /// <example>{ "jobTitle": "Teller" }</example>
    [Required]
    public required IReadOnlyDictionary<string, string?> Fields { get; init; }
}

/// <summary>Chooses another password.</summary>
public sealed record ChangeOwnPasswordRequest
{
    /// <summary>The password until now.</summary>
    /// <example>Correct-horse-9</example>
    [Required]
    public required string CurrentPassword { get; init; }

    /// <summary>The new password.</summary>
    /// <example>Battery-staple-9</example>
    [Required]
    public required string NewPassword { get; init; }
}

/// <summary>Uses an uploaded image as avatar.</summary>
public sealed record SetOwnAvatarRequest
{
    /// <summary>The uploaded file.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d4a</example>
    public required Guid FileId { get; init; }
}
