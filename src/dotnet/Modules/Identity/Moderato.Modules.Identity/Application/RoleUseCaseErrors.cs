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
    ConcurrencyConflictError);

internal union OneTimePasswordError(
    UserNotFoundError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    OwnPasswordError,
    NoLocalAccountError,
    LastTenantAdminError,
    ConcurrencyConflictError);

internal union SwitchUserError(
    UserNotFoundError,
    OwnAccountError,
    UserOnOtherUnitsError,
    PermissionsNotHeldError,
    LastTenantAdminError,
    ConcurrencyConflictError);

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
    ConcurrencyConflictError);

internal union AssignRoleError(
    RoleNotFoundError,
    RoleDisabledError,
    RoleLevelError,
    PermissionsNotHeldError,
    UserNotFoundError,
    UnitNotFoundError,
    TooManyRolesError,
    LastTenantAdminError,
    ExternalRolesError);
