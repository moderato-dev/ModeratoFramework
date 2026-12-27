using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal union SaveTenantError(
    TenantSlugTakenError,
    ConcurrencyConflictError);

internal union CreateTenantWithAdminError(
    InvalidTenantNameError,
    TenantExistsError,
    TenantSlugTakenError,
    InvalidAdminEmailError,
    FirstAdminNotSupportedError)
{
    public static implicit operator CreateTenantWithAdminError(CreateTenantError error) => error switch
    {
        InvalidTenantNameError e => e,
        TenantExistsError e => e,
        TenantSlugTakenError e => e,
    };
}

internal union RenameTenantError(
    InvalidTenantNameError,
    TenantNotFoundError,
    TenantSlugTakenError,
    StaleVersionError,
    ConcurrencyConflictError);

internal union ChangeTenantStatusError(
    TenantNotFoundError,
    ConcurrencyConflictError);

internal union TenantUsersError(
    TenantNotFoundError,
    TenantUsersNotSupportedError,
    UserNotFoundError,
    LastTenantAdminError,
    ConcurrencyConflictError);

internal union ReleaseSlugError(
    TenantSlugNotFoundError,
    TenantSlugInUseError,
    ConcurrencyConflictError);

internal union ChangeTenantProfileError(
    InvalidTenantNameError,
    InvalidTenantContactError,
    TenantNotFoundError,
    StaleVersionError,
    ConcurrencyConflictError);
