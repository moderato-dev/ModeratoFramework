using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Infrastructure.Database.Configurations;

internal sealed class DiscountCodeEntityTypeConfiguration : IEntityTypeConfiguration<DiscountCode>
{
    public void Configure(EntityTypeBuilder<DiscountCode> builder)
    {
        builder.ToTable("DiscountCodes");
        builder.IsSharedAcrossUnits();
        builder.Property(d => d.Code).HasMaxLength(DiscountCodeConstants.CodeMaxLength);
        builder.Ignore(d => d.Redemptions);
        builder.PrimitiveCollection<List<OrderId>>("_redemptions").HasColumnName("Redemptions")
            // EF Core's JSON array of order IDs (the list behind the read-only Redemptions)
            .HasColumnType("nvarchar(max)");
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasIndex(TenantOwnership.TenantIdProperty, nameof(DiscountCode.Code))
            .IsUnique()
            .HasDatabaseName(ReservationsDbContext.UniqueCodeIndex);
        builder.HasAuditColumns();
    }
}
