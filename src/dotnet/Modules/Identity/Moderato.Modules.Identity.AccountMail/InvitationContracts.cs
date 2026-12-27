using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>Invites a person by mail.</summary>
public sealed record InviteUserRequest
{
    /// <summary>The address that gets the mail.</summary>
    /// <example>ada@contoso.test</example>
    [Required, EmailAddress, MaxLength(StringLengths.Default)]
    public required string Email { get; init; }

    /// <summary>The keys of the roles the person gets; none is possible without a unit.</summary>
    /// <example>["viewer"]</example>
    [MaxLength(100)]
    public IReadOnlyList<string> Roles { get; init; } = [];

    /// <summary>The unit the roles are for; null: the whole tenant (or app).</summary>
    /// <example>0193f000-0000-7000-8000-000000000007</example>
    public Guid? UnitId { get; init; }
}

/// <summary>An invitation that nobody accepted yet.</summary>
public sealed record InvitationItem
{
    /// <summary>The invitation.</summary>
    /// <example>0193f000-0000-7000-8000-000000000042</example>
    public required Guid InvitationId { get; init; }

    /// <summary>The invited address.</summary>
    /// <example>ada@contoso.test</example>
    public required string Email { get; init; }

    /// <summary>The roles the person gets.</summary>
    public required IReadOnlyList<RoleOption> Roles { get; init; }

    /// <summary>The unit the roles are for; null: the whole tenant (or app).</summary>
    /// <example>0193f000-0000-7000-8000-000000000007</example>
    public Guid? UnitId { get; init; }

    /// <summary>The name of the unit.</summary>
    /// <example>Brussels</example>
    public string? UnitName { get; init; }

    /// <summary>When the person was invited.</summary>
    /// <example>2026-12-01T09:00:00+00:00</example>
    public required DateTimeOffset InvitedAt { get; init; }

    /// <summary>When the last mail was sent.</summary>
    /// <example>2026-12-02T09:00:00+00:00</example>
    public required DateTimeOffset SentAt { get; init; }

    /// <summary>When the link stops.</summary>
    /// <example>2026-12-09T09:00:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>The link does not work any more: send it again.</summary>
    /// <example>false</example>
    public required bool IsExpired { get; init; }
}

/// <summary>What the caller can invite with.</summary>
public sealed record InvitationChoicesResponse
{
    /// <summary>The caller can invite for the whole tenant (or app), not only for units.</summary>
    /// <example>true</example>
    public required bool IsEverywhere { get; init; }

    /// <summary>The roles the caller can give.</summary>
    public required IReadOnlyList<AssignableRoleItem> Roles { get; init; }
}

/// <summary>Opens the page of an invitation.</summary>
public sealed record OpenInvitationRequest
{
    /// <summary>The token of the link.</summary>
    /// <example>tJ4mQ0b7Xo2kVd9LhRz5</example>
    [Required, MaxLength(StringLengths.Default)]
    public required string Token { get; init; }
}

/// <summary>What the page of an invitation shows, and how to go on.</summary>
public sealed record OpenInvitationResponse
{
    /// <summary>The invited address.</summary>
    /// <example>ada@contoso.test</example>
    public required string Email { get; init; }

    /// <summary>The name of the tenant; null: the app has none.</summary>
    /// <example>Contoso</example>
    public string? TenantName { get; init; }

    /// <summary>Where the sign-in that accepts starts; null: the person chooses a password on the page.</summary>
    /// <example>/bff/login</example>
    public string? SignInPath { get; init; }

    /// <summary>What a password must have; null: the person signs in with a provider.</summary>
    public OwnPasswordRules? PasswordRules { get; init; }
}

/// <summary>Accepts an invitation with a new local account.</summary>
public sealed record AcceptInvitationRequest
{
    /// <summary>The token of the link.</summary>
    /// <example>tJ4mQ0b7Xo2kVd9LhRz5</example>
    [Required, MaxLength(StringLengths.Default)]
    public required string Token { get; init; }

    /// <summary>The name of the person.</summary>
    /// <example>Ada Lovelace</example>
    [Required, MaxLength(StringLengths.Default)]
    public required string DisplayName { get; init; }

    /// <summary>The password of the new account.</summary>
    /// <example>correct horse battery 9</example>
    [Required]
    public required string NewPassword { get; init; }
}
