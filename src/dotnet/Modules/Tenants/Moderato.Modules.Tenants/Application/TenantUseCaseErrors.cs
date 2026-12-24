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

internal union RenameTenantError(
    InvalidTenantNameError,
    TenantNotFoundError,
    TenantSlugTakenError,
    StaleVersionError,
    ConcurrencyConflictError);

internal union ChangeTenantStatusError(
    TenantNotFoundError,
    ConcurrencyConflictError);

internal union ReleaseSlugError(
    TenantSlugNotFoundError,
    TenantSlugInUseError,
    ConcurrencyConflictError);
