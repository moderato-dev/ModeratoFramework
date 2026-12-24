namespace Moderato.Modules.Tenants.Contracts;

/// <summary>Why <see cref="ITenants.CreateAsync"/> created nothing.</summary>
public union CreateTenantError(
    InvalidTenantNameError,
    TenantExistsError,
    TenantSlugTakenError);
