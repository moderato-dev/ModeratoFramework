using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>One user: the profile and the ways to sign in.</summary>
public sealed record UserResponse
{
    /// <summary>The app user ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required Guid AppUserId { get; init; }

    /// <summary>The name shown in the app.</summary>
    /// <example>Ada Lovelace</example>
    public required string DisplayName { get; init; }

    /// <summary>The name a local account signs in with; empty for an external user.</summary>
    /// <example>ada@example.com</example>
    public string? UserName { get; init; }

    /// <summary>The e-mail address, when the app keeps one.</summary>
    /// <example>ada@example.com</example>
    public string? Email { get; init; }

    /// <summary>Whether the user can sign in.</summary>
    /// <example>true</example>
    public required bool IsEnabled { get; init; }

    /// <summary>Whether this is the caller.</summary>
    /// <example>false</example>
    public required bool IsOwnAccount { get; init; }

    /// <summary>Whether an identity provider owns the account: the profile is read-only and there is no password
    /// here.</summary>
    /// <example>true</example>
    public required bool IsExternal { get; init; }

    /// <summary>Whether the user can sign in with a password of this app.</summary>
    /// <example>false</example>
    public required bool HasPassword { get; init; }

    /// <summary>Whether that password works once: the user then chooses an own one.</summary>
    /// <example>false</example>
    public required bool HasOneTimePassword { get; init; }

    /// <summary>Whether the sign-in with the password asks for a second step.</summary>
    /// <example>true</example>
    public required bool HasTwoFactor { get; init; }

    /// <summary>The accounts at identity providers the user can sign in with.</summary>
    public required IReadOnlyList<UserLoginItem> Logins { get; init; }

    /// <summary>The last sign-in; empty: never.</summary>
    /// <example>2026-12-24T09:30:00+00:00</example>
    public DateTimeOffset? LastSignInAt { get; init; }
}

/// <summary>An account at an identity provider.</summary>
public sealed record UserLoginItem
{
    /// <summary>The login, to remove it.</summary>
    /// <example>9f86d081884c7d659a2feaa0c55ad015</example>
    public required string LoginId { get; init; }

    /// <summary>The sign-in scheme.</summary>
    /// <example>Moderato.Bff.OpenIdConnect</example>
    public required string Scheme { get; init; }

    /// <summary>The identity provider, when the scheme knows several.</summary>
    /// <example>https://login.example.com</example>
    public string? Issuer { get; init; }

    /// <summary>The name of the scheme on the sign-in page.</summary>
    /// <example>Company account</example>
    public string? DisplayName { get; init; }
}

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

/// <summary>A new one-time password. It is shown this once: the app keeps only its hash.</summary>
public sealed record OneTimePasswordResponse
{
    /// <summary>The password; the user chooses an own one at the next sign-in.</summary>
    /// <example>vK7-pQm2-xRt9-bNw4</example>
    public required string Password { get; init; }
}
