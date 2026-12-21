using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

/// <summary>The tenants from configuration (<see cref="MultiTenancyOptions"/>).</summary>
internal sealed class ConfigurationTenantCatalog(
    MultiTenancyOptions options
) : ITenantCatalog
{
    private readonly TenantInfo[] _tenants =
    [
        .. options.Tenants
            .Select(tenant => new TenantInfo(TenantId.From(tenant.Id), tenant.Name))
            .OrderBy(tenant => tenant.Id.Value, StringComparer.Ordinal),
    ];

    public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TenantInfo>>(_tenants);

    public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(Array.Find(_tenants, tenant => tenant.Id == tenantId));
}
