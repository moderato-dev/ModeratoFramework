using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Catalog.Infrastructure.Database.Halls;
using Catalog.Infrastructure.Database.Performances;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.StronglyTypedValues;
using Moderato.MultiTenancy.Abstractions;

namespace Catalog.Infrastructure.Database;

/// <summary>
/// The module's DbContext: schema <c>catalog</c>, typed IDs, tenant isolation, the framework's outbox, inbox and idempotency
/// tables, and the halls and performances. The tables are created by the migrations, never by EF Core.
/// </summary>
public sealed class CatalogDbContext(
    DbContextOptions<CatalogDbContext> options, ITenantContext tenantContext, IEnumerable<IStronglyTypedValueCatalog> catalogs)
    : DbContext(options), ITenantIsolatedDbContext
{
    /// <inheritdoc />
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    internal DbSet<HallRow> Halls => Set<HallRow>();

    internal DbSet<PerformanceRow> Performances => Set<PerformanceRow>();

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseStronglyTypedValues(catalogs);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(CatalogNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        modelBuilder.Entity<HallRow>(hall =>
        {
            hall.ToTable("Halls");
            hall.Property(h => h.Name).HasMaxLength(HallConstants.NameMaxLength);
            hall.HasVersion(h => h.Version);
            hall.IsTenantOwned();
            hall.HasAuditColumns();
        });
        modelBuilder.Entity<PerformanceRow>(performance =>
        {
            performance.ToTable("Performances");
            performance.Property(p => p.Title).HasMaxLength(PerformanceConstants.TitleMaxLength);
            performance.Property(p => p.State).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            performance.HasVersion(p => p.Version);
            performance.IsTenantOwned();
            performance.HasAuditColumns();
        });
    }
}
