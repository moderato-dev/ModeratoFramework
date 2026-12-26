using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Passkeys;

/// <summary>The browser's answer does not fit the question, the device did not verify the user, or it took too
/// long.</summary>
public sealed record PasskeyNotAddedError() : InvalidError("identity.passkey-not-added");

/// <summary>The user has no such passkey.</summary>
public sealed record PasskeyNotFoundError() : NotFoundError("identity.passkey-not-found");

internal union OwnPasskeyError(
    UserNotFoundError,
    NoPasswordError,
    WrongPasswordError,
    PasswordLockedOutError,
    PasskeyNotAddedError,
    PasskeyNotFoundError,
    ConcurrencyConflictError)
{
    public static implicit operator OwnPasskeyError(PasswordCheckError error) => error switch
    {
        UserNotFoundError e => e,
        NoPasswordError e => e,
        WrongPasswordError e => e,
        PasswordLockedOutError e => e,
    };
}
