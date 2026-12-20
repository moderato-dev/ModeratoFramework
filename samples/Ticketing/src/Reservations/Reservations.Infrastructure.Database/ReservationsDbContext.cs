using Moderato.Contracts;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Reservations.Infrastructure.Database.DiscountCodes;
using Reservations.Infrastructure.Database.Orders;
using Reservations.Infrastructure.Database.Seatings;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.StronglyTypedValues;
using Moderato.MultiTenancy.Abstractions;

namespace Reservations.Infrastructure.Database;

/// <summary>
/// The module's DbContext: schema <c>reservations</c>, typed IDs, tenant isolation, the framework's outbox, inbox and idempotency
/// tables, and the seatings, orders and discount codes. The tables are created by the migrations, never by EF Core.
/// </summary>
public sealed class ReservationsDbContext(
    DbContextOptions<ReservationsDbContext> options, ITenantContext tenantContext, IEnumerable<IStronglyTypedValueCatalog> catalogs)
    : DbContext(options), ITenantIsolatedDbContext
{
    /// <inheritdoc />
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    internal DbSet<SeatingRow> Seatings => Set<SeatingRow>();

    internal DbSet<OrderRow> Orders => Set<OrderRow>();

    internal DbSet<DiscountCodeRow> DiscountCodes => Set<DiscountCodeRow>();

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(catalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ReservationsNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        modelBuilder.Entity<SeatingRow>(seating =>
        {
            seating.ToTable("Seatings");
            seating.Property(s => s.Seats).HasColumnType("nvarchar(max)");
            seating.Property(s => s.PriceLevel).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            seating.Property(s => s.ClosedReason).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            seating.HasVersion(s => s.Version);
            seating.IsTenantOwned();
            seating.HasAuditColumns();
        });
        modelBuilder.Entity<OrderRow>(order =>
        {
            order.ToTable("Orders");
            order.Property(o => o.CustomerId).HasMaxLength(OrderConstants.CustomerIdMaxLength);
            order.Property(o => o.State).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            order.Property(o => o.PriceLevel).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            order.Property(o => o.CancellationReason).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
            order.Property(o => o.DiscountCode).HasMaxLength(DiscountCodeConstants.CodeMaxLength);
            order.Property(o => o.BuyerEmail).HasMaxLength(StringLengths.Email);
            order.Property(o => o.BuyerName).HasMaxLength(StringLengths.Name);
            order.Property(o => o.Lines).HasColumnType("nvarchar(max)");
            order.Property(o => o.RejectedPayments).HasColumnType("nvarchar(max)");
            order.HasVersion(o => o.Version);
            order.IsTenantOwned();
            order.HasAuditColumns();
        });
        modelBuilder.Entity<DiscountCodeRow>(discountCode =>
        {
            discountCode.ToTable("DiscountCodes");
            discountCode.Property(d => d.Code).HasMaxLength(DiscountCodeConstants.CodeMaxLength);
            discountCode.Property(d => d.Redemptions).HasColumnType("nvarchar(max)");
            discountCode.HasVersion(d => d.Version);
            discountCode.IsTenantOwned();
            discountCode.HasAuditColumns();
        });
    }
}
