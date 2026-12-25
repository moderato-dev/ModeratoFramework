using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The link is wrong, used or expired: ask a new mail.</summary>
public sealed record InvalidLinkError() : InvalidError("identity.link-invalid");

/// <summary>The account is not a local account with an email address of its own.</summary>
public sealed record EmailNotChangeableError() : RuleViolationError("identity.email-not-changeable");

internal union ResetPasswordError(InvalidLinkError, NewPasswordRefusedError);
