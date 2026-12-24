using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

internal sealed class ConfigurationTenantCatalog(
    MultiTenancyOptions options
) : ITenantCatalog
{
    private readonly TenantInfo[] _tenants =
    [
        .. options.Tenants
            .Select(tenant => new TenantInfo(
                TenantId.Parse(tenant.Id, null),
                TenantSlug.From(tenant.Slug),
                tenant.Name))
            .OrderBy(tenant => tenant.Id.Value),
    ];

    public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TenantInfo>>(_tenants);

    public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(Array.Find(_tenants, tenant => tenant.Id == tenantId));
}
