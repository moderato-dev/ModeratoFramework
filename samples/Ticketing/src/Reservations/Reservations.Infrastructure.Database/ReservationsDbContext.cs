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
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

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
        modelBuilder.Entity<Seating>(seating =>
        {
            seating.ToTable("Seatings");
            seating.IsSharedAcrossUnits();
            seating.Property(s => s.PriceLevel).HasConversion<string>()
                .HasMaxLength(StringLengths.Code).IsUnicode(false);
            seating.Property(s => s.ClosedReason).HasConversion<string>()
                .HasMaxLength(StringLengths.Code).IsUnicode(false);
            seating.OwnsMany(s => s.Seats, seat =>
            {
                seat.ToTable("SeatingSeats");
                seat.WithOwner().HasForeignKey("PerformanceId");
                seat.Property(s => s.Label).HasMaxLength(SeatingConstants.LabelMaxLength);
                seat.Property(s => s.Row).HasMaxLength(SeatingConstants.LabelMaxLength);
                seat.Property(s => s.Zone).HasMaxLength(SeatingConstants.ZoneMaxLength);
                seat.Property(s => s.State).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
                seat.IsTenantOwned();
                seat.HasAuditColumns();
            });
            seating.HasVersion();
            seating.IsTenantOwned();
            seating.HasAuditColumns();
        });
        modelBuilder.Entity<Order>(order =>
        {
            order.ToTable("Orders");
            order.IsSharedAcrossUnits();
            order.Property(o => o.CustomerId).HasMaxLength(OrderConstants.CustomerIdMaxLength);
            order.Property(o => o.State).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
            order.Property(o => o.PriceLevel).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
            order.Property(o => o.CancellationReason).HasConversion<string>()
                .HasMaxLength(StringLengths.Code).IsUnicode(false);
            order.OwnsMany(o => o.Lines, line =>
            {
                line.ToTable("OrderLines");
                line.WithOwner().HasForeignKey("OrderId");
                line.Property(l => l.Seat).HasMaxLength(SeatingConstants.LabelMaxLength);
                line.Property(l => l.Row).HasMaxLength(SeatingConstants.LabelMaxLength);
                line.Property(l => l.Zone).HasMaxLength(SeatingConstants.ZoneMaxLength);
                line.Property(l => l.TicketType).HasConversion<string>()
                    .HasMaxLength(StringLengths.Code).IsUnicode(false);
                line.IsTenantOwned();
                line.HasAuditColumns();
            });
            order.OwnsOne(o => o.DiscountCode, code =>
            {
                code.Property(c => c.DiscountCodeId).HasColumnName("DiscountCodeId");
                code.Property(c => c.Code).HasColumnName("DiscountCode").HasMaxLength(
                    DiscountCodeConstants.CodeMaxLength);
                code.Property(c => c.Percentage).HasColumnName("DiscountPercentage");
            });
            order.OwnsOne(o => o.Buyer, buyer =>
            {
                buyer.Property(b => b.Email).HasColumnName("BuyerEmail").HasMaxLength(StringLengths.Email);
                buyer.Property(b => b.Name).HasColumnName("BuyerName").HasMaxLength(StringLengths.Name);
            });
            // EF Core's JSON array of payment IDs
            order.PrimitiveCollection(o => o.RejectedPayments).HasColumnType("nvarchar(max)");
            order.HasVersion();
            order.IsTenantOwned();
            order.HasAuditColumns();
        });
        modelBuilder.Entity<DiscountCode>(discountCode =>
        {
            discountCode.ToTable("DiscountCodes");
            discountCode.IsSharedAcrossUnits();
            discountCode.Property(d => d.Code).HasMaxLength(DiscountCodeConstants.CodeMaxLength);
            discountCode.Ignore(d => d.Redemptions);
            discountCode.PrimitiveCollection<List<OrderId>>("_redemptions").HasColumnName("Redemptions")
                // EF Core's JSON array of order IDs (the list behind the read-only Redemptions)
                .HasColumnType("nvarchar(max)");
            discountCode.HasVersion();
            discountCode.IsTenantOwned();
            discountCode.HasIndex(TenantOwnership.TenantIdProperty, nameof(DiscountCode.Code))
                .IsUnique()
                .HasDatabaseName(UniqueCodeIndex);
            discountCode.HasAuditColumns();
        });
    }
}
