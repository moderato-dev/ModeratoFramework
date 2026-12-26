using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.TwoFactor;

/// <summary>At the sign-in: the code, recovery code or passkey is not right, or the account is locked for a while: one
/// answer for all.</summary>
public sealed record SecondStepRefusedError() : InvalidError("identity.second-step-refused");

/// <summary>A code to reset the second step was sent less than a minute ago.</summary>
public sealed record ResetCodeTooSoonError() : RuleViolationError("identity.reset-code-too-soon");

/// <summary>The code does not belong to the new authenticator app, or setting it up took too long.</summary>
public sealed record AuthenticatorCodeWrongError() : InvalidError("identity.authenticator-code-wrong");

/// <summary>The account has no second step.</summary>
public sealed record TwoFactorOffError() : RuleViolationError("identity.two-factor-off");

/// <summary>An administrator does not reset the own second step.</summary>
public sealed record OwnSecondStepError() : RuleViolationError("identity.own-second-step");

internal union OwnTwoFactorError(
    UserNotFoundError,
    NoPasswordError,
    WrongPasswordError,
    PasswordLockedOutError,
    AuthenticatorCodeWrongError,
    TwoFactorOffError,
    ConcurrencyConflictError)
{
    public static implicit operator OwnTwoFactorError(PasswordCheckError error) => error switch
    {
        UserNotFoundError e => e,
        NoPasswordError e => e,
        WrongPasswordError e => e,
        PasswordLockedOutError e => e,
    };
}

internal union ResetTwoFactorError(
    UserNotFoundError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    OwnSecondStepError,
    TwoFactorOffError,
    ConcurrencyConflictError)
{
    public static implicit operator ResetTwoFactorError(UserGuardError error) => error switch
    {
        UserNotFoundError e => e,
        UserOnOtherUnitsError e => e,
        PermissionsNotHeldError e => e,
    };
}
