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
    ConcurrencyConflictError);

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
    ConcurrencyConflictError);
