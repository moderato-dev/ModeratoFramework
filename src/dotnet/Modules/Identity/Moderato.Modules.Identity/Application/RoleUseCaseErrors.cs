using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal union SaveRoleError(
    RoleNameTakenError,
    DefaultRoleUsersChangedError,
    TooManyRolesError,
    ConcurrencyConflictError);

internal union SaveAssignmentError(
    UserNotFoundError,
    TooManyRolesError);

internal union RoleError(
    RoleNotFoundError,
    InvalidRoleNameError,
    UnknownPermissionsError,
    PermissionsNotHeldError,
    RoleNameTakenError,
    StaticRoleReadOnlyError,
    RoleNotStaticError,
    RoleDisabledError,
    RoleLevelError,
    DefaultRoleUsersChangedError,
    TooManyRolesError,
    StaleVersionError,
    ConcurrencyConflictError)
{
    public static implicit operator RoleError(SaveRoleError error) => error switch
    {
        RoleNameTakenError e => e,
        DefaultRoleUsersChangedError e => e,
        TooManyRolesError e => e,
        ConcurrencyConflictError e => e,
    };
}

internal union AssignRoleError(
    RoleNotFoundError,
    RoleDisabledError,
    RoleLevelError,
    PermissionsNotHeldError,
    UserNotFoundError,
    UnitNotFoundError,
    TooManyRolesError)
{
    public static implicit operator AssignRoleError(SaveAssignmentError error) => error switch
    {
        UserNotFoundError e => e,
        TooManyRolesError e => e,
    };
}
