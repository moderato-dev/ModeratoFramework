namespace Moderato.MultiTenancy.EntityFrameworkCore;

/// <summary>A DbContext with tenant-owned rows. The tenant query filter reads <see cref="TenantIsolation"/> of the
/// DbContext that runs the query: <c>public TenantIsolation TenantIsolation { get; } =
/// new(tenantContext);</c></summary>
public interface ITenantIsolatedDbContext
{
    /// <summary>The tenant of this DbContext's scope, and the host-maintenance bypass.</summary>
    TenantIsolation TenantIsolation { get; }
}
