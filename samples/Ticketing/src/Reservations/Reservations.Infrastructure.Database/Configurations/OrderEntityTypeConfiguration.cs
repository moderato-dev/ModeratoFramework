using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Infrastructure.Database.Configurations;

internal sealed class OrderEntityTypeConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.IsSharedAcrossUnits();
        builder.Property(o => o.CustomerId).HasMaxLength(OrderConstants.CustomerIdMaxLength);
        builder.Property(o => o.State).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.Property(o => o.PriceLevel).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.Property(o => o.CancellationReason).HasConversion<string>()
            .HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.OwnsMany(o => o.Lines, line =>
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
        builder.OwnsOne(o => o.DiscountCode, code =>
        {
            code.Property(c => c.DiscountCodeId).HasColumnName("DiscountCodeId");
            code.Property(c => c.Code).HasColumnName("DiscountCode").HasMaxLength(
                DiscountCodeConstants.CodeMaxLength);
            code.Property(c => c.Percentage).HasColumnName("DiscountPercentage");
        });
        builder.OwnsOne(o => o.Buyer, buyer =>
        {
            buyer.Property(b => b.Email).HasColumnName("BuyerEmail").HasMaxLength(StringLengths.Email);
            buyer.Property(b => b.Name).HasColumnName("BuyerName").HasMaxLength(StringLengths.Name);
        });
        // EF Core's JSON array of payment IDs
        builder.PrimitiveCollection(o => o.RejectedPayments).HasColumnType("nvarchar(max)");
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasAuditColumns();
    }
}
