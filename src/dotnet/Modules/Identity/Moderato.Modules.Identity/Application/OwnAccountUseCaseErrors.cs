using Moderato.Files.Abstractions;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal union SaveOwnProfileError(
    UserNotFoundError,
    InvalidProfileNameError,
    ProfileNameReadOnlyError,
    UnknownLanguageError,
    UnknownTimeZoneError,
    InvalidProfileFieldError,
    StaleVersionError,
    ConcurrencyConflictError);

internal union SetOwnAvatarError(
    UserNotFoundError,
    FileErrors.Unknown,
    FileErrors.NotClean,
    ConcurrencyConflictError);

internal union RemoveOwnAvatarError(
    UserNotFoundError,
    ConcurrencyConflictError);

internal union PasswordCheckError(
    UserNotFoundError,
    NoPasswordError,
    WrongPasswordError,
    PasswordLockedOutError);

internal union ChangeOwnPasswordError(
    UserNotFoundError,
    NoPasswordError,
    WrongPasswordError,
    PasswordLockedOutError,
    UnchangedPasswordError,
    NewPasswordRefusedError)
{
    public static implicit operator ChangeOwnPasswordError(PasswordCheckError error) => error switch
    {
        UserNotFoundError e => e,
        NoPasswordError e => e,
        WrongPasswordError e => e,
        PasswordLockedOutError e => e,
    };
}
