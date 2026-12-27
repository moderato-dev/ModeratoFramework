namespace Moderato.Modules.Tenants.Contracts;

/// <summary>Why <see cref="ITenantCreator.CreateAsync"/> created nothing.</summary>
public union CreateTenantError(
    InvalidTenantNameError,
    TenantExistsError,
    TenantSlugTakenError);
