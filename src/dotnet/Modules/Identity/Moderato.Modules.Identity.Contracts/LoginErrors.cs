using Moderato.Results;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>The user does not have this login (any more).</summary>
/// <param name="LoginId">The login.</param>
public sealed record LoginNotFoundError(string LoginId) : NotFoundError("identity.login-not-found");

/// <summary>Without its last login nobody could sign in as this user.</summary>
public sealed record LastLoginError() : RuleViolationError("identity.last-login");

/// <summary>A user is merged with another one, not with itself.</summary>
public sealed record MergeWithItselfError() : RuleViolationError("identity.merge-with-itself");

/// <summary>A blocked user is not merged: its logins would work again.</summary>
/// <param name="AppUserId">The blocked user.</param>
public sealed record MergeBlockedUserError(Guid AppUserId) : RuleViolationError("identity.merge-blocked-user");

/// <summary>The user that goes has a password of this app, which cannot move: let this one stay.</summary>
/// <param name="AppUserId">The user with the password.</param>
public sealed record MergeLocalAccountError(Guid AppUserId) : RuleViolationError("identity.merge-local-account");

/// <summary>Nobody merges their own account as an administrator: the account page proves both logins.</summary>
public sealed record MergeOwnAccountError() : RuleViolationError("identity.merge-own-account");
