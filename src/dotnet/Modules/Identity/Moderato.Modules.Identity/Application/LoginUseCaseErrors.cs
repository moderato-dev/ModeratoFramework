using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal union SaveLoginError(
    LoginNotFoundError,
    LastLoginError,
    ConcurrencyConflictError);

internal union RemoveLoginError(
    UserNotFoundError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    LoginNotFoundError,
    LastLoginError,
    ConcurrencyConflictError)
{
    public static implicit operator RemoveLoginError(UserGuardError error) => error switch
    {
        UserNotFoundError e => e,
        UserOnOtherUnitsError e => e,
        PermissionsNotHeldError e => e,
    };

    public static implicit operator RemoveLoginError(SaveLoginError error) => error switch
    {
        LoginNotFoundError e => e,
        LastLoginError e => e,
        ConcurrencyConflictError e => e,
    };
}

internal union SaveMergeError(
    UserNotFoundError,
    MergeBlockedUserError,
    MergeLocalAccountError,
    TooManyRolesError,
    ConcurrencyConflictError);

internal union MergeUsersError(
    UserNotFoundError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    MergeWithItselfError,
    MergeOwnAccountError,
    MergeBlockedUserError,
    MergeLocalAccountError,
    TooManyRolesError,
    ConcurrencyConflictError)
{
    public static implicit operator MergeUsersError(UserGuardError error) => error switch
    {
        UserNotFoundError e => e,
        UserOnOtherUnitsError e => e,
        PermissionsNotHeldError e => e,
    };

    public static implicit operator MergeUsersError(SaveMergeError error) => error switch
    {
        UserNotFoundError e => e,
        MergeBlockedUserError e => e,
        MergeLocalAccountError e => e,
        TooManyRolesError e => e,
        ConcurrencyConflictError e => e,
    };
}
