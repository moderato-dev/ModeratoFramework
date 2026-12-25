using Catalog.Application.Contracts.Venues;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Halls;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
using Moderato.EntityFrameworkCore.Units;
using Moderato.MultiTenancy.Abstractions;
using Moderato.StronglyTypedValues;
using Moderato.Units;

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
        modelBuilder.HasDefaultSchema(CatalogNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        // Venues are the unit type; halls and performances are the same in every venue.
        modelBuilder.Entity<Venue>().ToTable("Venues").IsUnit().IsTenantOwned();
        modelBuilder.Entity<Hall>(hall =>
        {
            hall.ToTable("Halls");
            hall.IsSharedAcrossUnits();
            hall.Property(h => h.Name).HasMaxLength(StringLengths.Name)
                .HasConversion(name => name.Value, value => HallName.FromStorage(value));
            hall.Ignore(h => h.Layout);
            hall.OwnsMany(h => h.Seats, seat =>
            {
                seat.ToTable("HallSeats");
                seat.WithOwner().HasForeignKey("HallId");
                seat.Property(s => s.ZoneName).HasColumnName("Zone").HasMaxLength(HallConstants.ZoneNameMaxLength);
                seat.Property(s => s.RowLabel).HasColumnName("Row").HasMaxLength(HallConstants.LabelMaxLength);
                seat.Property(s => s.SeatLabel).HasColumnName("Seat").HasMaxLength(HallConstants.LabelMaxLength);
                seat.IsTenantOwned();
                seat.HasAuditColumns();
            });
            hall.HasVersion();
            hall.IsTenantOwned();
            hall.HasAuditColumns();
        });
        modelBuilder.Entity<Performance>(performance =>
        {
            performance.ToTable("Performances");
            performance.IsSharedAcrossUnits();
            performance.Property(p => p.Title).HasMaxLength(StringLengths.Name)
                .HasConversion(title => title.Value, value => PerformanceTitle.FromStorage(value));
            performance.ComplexProperty(p => p.Times, times =>
            {
                times.Property(t => t.Start).HasColumnName("StartsAt");
                times.Property(t => t.End).HasColumnName("EndsAt");
            });
            performance.Property(p => p.State).HasConversion<string>()
                .HasMaxLength(StringLengths.Code).IsUnicode(false);
            performance.Ignore(p => p.PriceList);
            performance.OwnsMany(p => p.Prices, price =>
            {
                price.ToTable("PerformancePrices");
                price.WithOwner().HasForeignKey("PerformanceId");
                price.Property(p => p.ZoneName).HasColumnName("Zone").HasMaxLength(HallConstants.ZoneNameMaxLength);
                price.Property(p => p.TicketType).HasConversion<string>()
                    .HasMaxLength(StringLengths.Code).IsUnicode(false);
                price.IsTenantOwned();
                price.HasAuditColumns();
            });
            performance.HasVersion();
            performance.IsTenantOwned();
            performance.HasAuditColumns();
        });
    }
}
