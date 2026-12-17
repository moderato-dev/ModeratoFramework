namespace Moderato.EntityFrameworkCore.MultiTenancy;

/// <summary>
/// A DbContext with tenant-owned rows. The tenant query filter reads <see cref="TenantIsolation"/> of the DbContext that
/// runs the query, so one cached model serves every tenant.
/// </summary>
/// <example><code>
/// public sealed class BankingDbContext(DbContextOptions&lt;BankingDbContext&gt; options, ITenantContext tenantContext)
///     : DbContext(options), ITenantIsolatedDbContext
/// {
///     public TenantIsolation TenantIsolation { get; } = new(tenantContext);
/// }
/// </code></example>
public interface ITenantIsolatedDbContext
{
    /// <summary>The tenant of this DbContext's scope, and the host-maintenance bypass.</summary>
    TenantIsolation TenantIsolation { get; }
}
