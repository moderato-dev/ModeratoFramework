using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Infrastructure.Database.Configurations;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.StronglyTypedValues;
using Moderato.StronglyTypedValues.EntityFrameworkCore;
using Moderato.Units;
using Moderato.Units.EntityFrameworkCore;

namespace Catalog.Infrastructure.Database;

public sealed class CatalogDbContext(
    DbContextOptions<CatalogDbContext> options,
    ITenantContext tenantContext,
    IUnitContext unitContext,
    IEnumerable<IStronglyTypedValueCatalog> catalogs
) : DbContext(options),
    ITenantIsolatedDbContext,
    IUnitIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    public UnitIsolation UnitIsolation { get; } = new(unitContext);

    internal DbSet<Hall> Halls => Set<Hall>();

    internal DbSet<Performance> Performances => Set<Performance>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(catalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(CatalogNames.Module);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        // Venues are the unit type; halls and performances are the same in every venue.
        modelBuilder.ApplyConfiguration(new VenueEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new HallEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new PerformanceEntityTypeConfiguration());
    }
}
