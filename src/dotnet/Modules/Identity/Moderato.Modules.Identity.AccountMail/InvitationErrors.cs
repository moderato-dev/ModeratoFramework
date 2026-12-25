using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The link of the invitation cannot be used: wrong, used, expired, withdrawn or replaced by a new
/// one.</summary>
public sealed record InvalidInvitationError() : InvalidError("identity.invitation-invalid");

/// <summary>The invitation does not exist (any more), or not for this administrator.</summary>
/// <param name="InvitationId">The invitation.</param>
public sealed record InvitationNotFoundError(Guid InvitationId) : NotFoundError("identity.invitation-not-found");

/// <summary>The text is not one email address.</summary>
public sealed record InvalidInvitationEmailError() : InvalidError("identity.invitation-email-invalid");

/// <summary>The address is already of a user of the tenant (or app).</summary>
public sealed record AlreadyUserError() : StateConflictError("identity.invitation-already-user");

/// <summary>The address has an invitation: send that one again or withdraw it.</summary>
public sealed record AlreadyInvitedError() : StateConflictError("identity.invitation-already-sent");

/// <summary>An invitation for a unit gives at least one role there.</summary>
public sealed record InvitationWithoutRoleError() : RuleViolationError("identity.invitation-without-role");

/// <summary>Local accounts belong to no tenant: nobody is invited into one.</summary>
public sealed record LocalInvitationInTenantError() : RuleViolationError("identity.invitation-local-in-tenant");

internal union AcceptInvitationError(InvalidInvitationError, NewPasswordRefusedError);

internal union WithdrawInvitationError(InvitationNotFoundError, ConcurrencyConflictError);

internal union InvitationError(
    InvalidInvitationEmailError,
    AlreadyUserError,
    AlreadyInvitedError,
    InvitationWithoutRoleError,
    LocalInvitationInTenantError,
    InvitationNotFoundError,
    RoleNotFoundError,
    RoleDisabledError,
    RoleLevelError,
    PermissionsNotHeldError,
    UnitNotFoundError,
    TooManyRolesError,
    ExternalRolesError,
    ConcurrencyConflictError)
{
    public static implicit operator InvitationError(AssignRoleError error) => error switch
    {
        RoleNotFoundError e => e,
        RoleDisabledError e => e,
        RoleLevelError e => e,
        PermissionsNotHeldError e => e,
        UnitNotFoundError e => e,
        TooManyRolesError e => e,
        ExternalRolesError e => e,
        UserNotFoundError or LastTenantAdminError => throw new InvalidOperationException(
            "Checking the role of an invitation looks at no user."),
    };
}
