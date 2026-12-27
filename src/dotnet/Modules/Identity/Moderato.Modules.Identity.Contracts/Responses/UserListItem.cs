namespace Moderato.Modules.Identity.Contracts.Responses;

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
