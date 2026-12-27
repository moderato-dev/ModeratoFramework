using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;

namespace Catalog.Infrastructure.Database.Configurations;

internal sealed class HallEntityTypeConfiguration : IEntityTypeConfiguration<Hall>
{
    public void Configure(EntityTypeBuilder<Hall> builder)
    {
        builder.ToTable("Halls");
        builder.IsSharedAcrossUnits();
        builder.Property(h => h.Name).HasMaxLength(StringLengths.Name)
            .HasConversion(name => name.Value, value => HallName.FromStorage(value));
        builder.Ignore(h => h.Layout);
        builder.OwnsMany(h => h.Seats, seat =>
        {
            seat.ToTable("HallSeats");
            seat.WithOwner().HasForeignKey("HallId");
            seat.Property(s => s.ZoneName).HasColumnName("Zone").HasMaxLength(HallConstants.ZoneNameMaxLength);
            seat.Property(s => s.RowLabel).HasColumnName("Row").HasMaxLength(HallConstants.LabelMaxLength);
            seat.Property(s => s.SeatLabel).HasColumnName("Seat").HasMaxLength(HallConstants.LabelMaxLength);
            seat.IsTenantOwned();
            seat.HasAuditColumns();
        });
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasAuditColumns();
    }
}
