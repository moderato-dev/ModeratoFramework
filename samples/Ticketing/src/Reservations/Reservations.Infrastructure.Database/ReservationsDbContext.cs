using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.StronglyTypedValues;
using Moderato.StronglyTypedValues.EntityFrameworkCore;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database.Configurations;

namespace Reservations.Infrastructure.Database;

public sealed class ReservationsDbContext(
    DbContextOptions<ReservationsDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> catalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    internal const string UniqueCodeIndex = "UX_DiscountCodes_TenantId_Code";

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    internal DbSet<Seating> Seatings => Set<Seating>();

    internal DbSet<Order> Orders => Set<Order>();

    internal DbSet<DiscountCode> DiscountCodes => Set<DiscountCode>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(catalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ReservationsNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        modelBuilder.ApplyConfiguration(new SeatingEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new OrderEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new DiscountCodeEntityTypeConfiguration());
    }
}
