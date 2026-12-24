using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;

namespace Ticketing.Host.SigningUp;

public union SignUpError(
    InvalidTenantNameError,
    TenantExistsError,
    TenantSlugTakenError,
    InvalidAdminEmailError,
    HallErrors.InvalidName,
    HallErrors.InvalidLayout,
    HallErrors.CapacityExceeded)
{
    public static implicit operator SignUpError(CreateTenantError error) => error switch
    {
        InvalidTenantNameError e => e,
        TenantExistsError e => e,
        TenantSlugTakenError e => e,
    };

    public static implicit operator SignUpError(CreateHallError error) => error switch
    {
        HallErrors.InvalidName e => e,
        HallErrors.InvalidLayout e => e,
        HallErrors.CapacityExceeded e => e,
    };
}
