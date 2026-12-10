using System.Collections.ObjectModel;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Jobs.Tests.Fixtures;

/// <summary>A tenant catalog the test can change while the host runs.</summary>
public sealed class FakeTenantCatalog : ITenantCatalog
{
    public Collection<TenantInfo> Tenants { get; } = [new(new TenantId("acme"), "Acme"), new(new TenantId("globex"), "Globex")];

    public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TenantInfo>>([.. Tenants.OrderBy(t => t.Id.Value, StringComparer.Ordinal)]);

    public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(Tenants.FirstOrDefault(t => t.Id == tenantId));
}
