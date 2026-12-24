using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal interface ITenantStore
{
    Task<Tenant?> GetAsync(TenantId tenantId, CancellationToken cancellationToken);

    Task<SlugClaim?> GetClaimAsync(TenantSlug slug, CancellationToken cancellationToken);

    Task<IReadOnlyList<SlugClaim>> GetClaimsAsync(TenantId tenantId, CancellationToken cancellationToken);

    void Add(SlugClaim claim);

    void Remove(SlugClaim claim);

    Task<Result<SaveTenantError>> SaveAsync(Tenant tenant, CancellationToken cancellationToken);
}
