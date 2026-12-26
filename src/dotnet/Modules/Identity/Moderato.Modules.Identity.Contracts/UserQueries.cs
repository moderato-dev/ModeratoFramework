using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>The body of <c>QUERY /users</c>: the users of the caller's tenant (without a tenant: of the platform or the
/// app), by name. A caller with the permission on units only gets the users with a role there.</summary>
public sealed record UsersQuery : PageRequest
{
    /// <summary>Part of the display name.</summary>
    /// <example>ada</example>
    [MaxLength(StringLengths.Default)]
    public string? Search { get; init; }

    /// <summary>Only users who can sign in, or only disabled ones; empty: both.</summary>
    /// <example>true</example>
    public bool? IsEnabled { get; init; }

    /// <summary>Only users with this role (its key), on any level the caller sees.</summary>
    /// <example>teller</example>
    [MaxLength(StringLengths.Default)]
    public string? Role { get; init; }

    /// <summary>Only users who last signed in then; empty: all.</summary>
    /// <example>NotIn90Days</example>
    public LastSignIn? LastSignIn { get; init; }

    /// <summary>The column to sort on.</summary>
    /// <example>LastSignIn</example>
    public UserSort Sort { get; init; }

    /// <summary>The order of that column.</summary>
    /// <example>Descending</example>
    public SortDirection Direction { get; init; }
}

/// <summary>When a user last signed in.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<LastSignIn>))]
public enum LastSignIn
{
    /// <summary>In the last 7 days.</summary>
    In7Days,

    /// <summary>In the last 30 days.</summary>
    In30Days,

    /// <summary>Not in the last 90 days, or never.</summary>
    NotIn90Days,

    /// <summary>Never.</summary>
    Never,
}

/// <summary>The columns the users can be sorted on; the first is the default.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UserSort>))]
public enum UserSort
{
    /// <summary>The display name.</summary>
    Name,

    /// <summary>The last sign-in; never is lowest.</summary>
    LastSignIn,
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

    /// <summary>The email address: two users can have one name.</summary>
    /// <example>ada@example.com</example>
    public string? Email { get; init; }

    /// <summary>The user name: the last name to show when there is no display name or email address.</summary>
    /// <example>ada</example>
    public string? UserName { get; init; }

    /// <summary>Whether the user can sign in.</summary>
    /// <example>true</example>
    public required bool IsEnabled { get; init; }

    /// <summary>The last sign-in; empty: never.</summary>
    /// <example>2026-12-24T09:30:00+00:00</example>
    public DateTimeOffset? LastSignInAt { get; init; }
}

/// <summary>What the caller may do with users, on any level: for the navigation, the buttons and the filters.</summary>
public sealed record UserAccessResponse
{
    /// <summary>Whether the caller may see users, of the tenant or of a unit.</summary>
    /// <example>true</example>
    public required bool CanRead { get; init; }

    /// <summary>Whether the caller may disable users.</summary>
    /// <example>true</example>
    public required bool CanDisable { get; init; }

    /// <summary>Whether the caller may let disabled users in again.</summary>
    /// <example>true</example>
    public required bool CanEnable { get; init; }

    /// <summary>Whether the caller may change the profile of local accounts.</summary>
    /// <example>true</example>
    public required bool CanEdit { get; init; }

    /// <summary>Whether the caller may give local accounts a one-time password.</summary>
    /// <example>true</example>
    public required bool CanSetOneTimePassword { get; init; }

    /// <summary>Whether the caller may invite people, to the tenant or to a unit; false in an app without
    /// invitations.</summary>
    /// <example>true</example>
    public required bool CanInvite { get; init; }

    /// <summary>Whether the caller may reset the second step of local accounts; false in an app without that way
    /// back.</summary>
    /// <example>true</example>
    public required bool CanResetTwoFactor { get; init; }

    /// <summary>Whether the caller may take logins from users; false in an app without <c>AddLoginLinks</c>.</summary>
    /// <example>true</example>
    public required bool CanRemoveLogins { get; init; }

    /// <summary>Whether the caller may make one user of two; false in an app that does not allow it.</summary>
    /// <example>true</example>
    public required bool CanMerge { get; init; }

    /// <summary>Whether the caller may see the roles and permissions of users.</summary>
    /// <example>true</example>
    public required bool CanReadRoles { get; init; }

    /// <summary>Whether the caller may see the sessions and sign-in history of users.</summary>
    /// <example>true</example>
    public required bool CanReadSessions { get; init; }

    /// <summary>Whether the caller may end the sessions of users.</summary>
    /// <example>true</example>
    public required bool CanEndSessions { get; init; }

    /// <summary>The roles to filter on: for a caller with units only, the ones a unit can have.</summary>
    public required IReadOnlyList<RoleOption> Roles { get; init; }
}

/// <summary>A role to choose.</summary>
public sealed record RoleOption
{
    /// <summary>The key.</summary>
    /// <example>teller</example>
    public required string Role { get; init; }

    /// <summary>The display name.</summary>
    /// <example>teller</example>
    public required string Name { get; init; }
}
