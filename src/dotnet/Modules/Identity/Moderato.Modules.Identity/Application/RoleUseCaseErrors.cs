using Moderato.Modules.Identity.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity.Application;

internal union SaveRoleError(
    RoleNameTakenError,
    DefaultRoleUsersChangedError,
    TooManyRolesError,
    ConcurrencyConflictError);

internal union SaveAssignmentError(
    UserNotFoundError,
    TooManyRolesError,
    LastTenantAdminError);

internal union SaveUserError(
    UserNotFoundError,
    LastTenantAdminError,
    ConcurrencyConflictError);

internal union UserGuardError(
    UserNotFoundError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError);

internal union EditUserError(
    UserNotFoundError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    ProfileReadOnlyError,
    LastTenantAdminError,
    ConcurrencyConflictError)
{
    public static implicit operator EditUserError(UserGuardError error) => error switch
    {
        UserNotFoundError e => e,
        UserOnOtherUnitsError e => e,
        PermissionsNotHeldError e => e,
    };

    public static implicit operator EditUserError(SaveUserError error) => error switch
    {
        UserNotFoundError e => e,
        LastTenantAdminError e => e,
        ConcurrencyConflictError e => e,
    };
}

internal union OneTimePasswordError(
    UserNotFoundError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    OwnPasswordError,
    NoLocalAccountError,
    LastTenantAdminError,
    ConcurrencyConflictError)
{
    public static implicit operator OneTimePasswordError(UserGuardError error) => error switch
    {
        UserNotFoundError e => e,
        UserOnOtherUnitsError e => e,
        PermissionsNotHeldError e => e,
    };

    public static implicit operator OneTimePasswordError(SaveUserError error) => error switch
    {
        UserNotFoundError e => e,
        LastTenantAdminError e => e,
        ConcurrencyConflictError e => e,
    };
}

internal union SwitchUserError(
    UserNotFoundError,
    OwnAccountError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    LastTenantAdminError,
    ConcurrencyConflictError)
{
    public static implicit operator SwitchUserError(UserGuardError error) => error switch
    {
        UserNotFoundError e => e,
        UserOnOtherUnitsError e => e,
        PermissionsNotHeldError e => e,
    };

    public static implicit operator SwitchUserError(SaveUserError error) => error switch
    {
        UserNotFoundError e => e,
        LastTenantAdminError e => e,
        ConcurrencyConflictError e => e,
    };
}

internal union RoleError(
    RoleNotFoundError,
    InvalidRoleNameError,
    UnknownPermissionsError,
    PermissionsNotHeldError,
    RoleNameTakenError,
    StaticRoleReadOnlyError,
    RoleNotStaticError,
    RoleDisabledError,
    LastTenantAdminError,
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
    TooManyRolesError,
    LastTenantAdminError,
    ExternalRolesError)
{
    public static implicit operator AssignRoleError(SaveAssignmentError error) => error switch
    {
        UserNotFoundError e => e,
        TooManyRolesError e => e,
        LastTenantAdminError e => e,
    };
}
