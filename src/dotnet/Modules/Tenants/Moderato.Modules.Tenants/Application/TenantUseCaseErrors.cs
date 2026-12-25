using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal union SaveTenantError(
    TenantSlugTakenError,
    ConcurrencyConflictError)
{
    public static implicit operator RenameTenantError(SaveTenantError error) => error switch
    {
        TenantSlugTakenError e => e,
        ConcurrencyConflictError e => e,
    };
}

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
    ConcurrencyConflictError)
{
    public static implicit operator TenantUsersError(SwitchTenantUserError error) => error switch
    {
        UserNotFoundError e => e,
        LastTenantAdminError e => e,
        ConcurrencyConflictError e => e,
    };
}

internal union ReleaseSlugError(
    TenantSlugNotFoundError,
    TenantSlugInUseError,
    ConcurrencyConflictError);

internal union OwnTenantProfileError(
    NoOwnTenantError,
    TenantNotFoundError);

internal union ChangeTenantProfileError(
    InvalidTenantNameError,
    InvalidTenantContactError,
    NoOwnTenantError,
    TenantNotFoundError,
    StaleVersionError,
    ConcurrencyConflictError)
{
    public static implicit operator ChangeTenantProfileError(SaveTenantError error) => error switch
    {
        // The slug does not change here, so only a concurrent change can fail the save.
        TenantSlugTakenError => new ConcurrencyConflictError(),
        ConcurrencyConflictError e => e,
    };
}
