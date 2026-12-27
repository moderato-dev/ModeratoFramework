using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Infrastructure.Database.Configurations;

internal sealed class SeatingEntityTypeConfiguration : IEntityTypeConfiguration<Seating>
{
    public void Configure(EntityTypeBuilder<Seating> builder)
    {
        builder.ToTable("Seatings");
        builder.IsSharedAcrossUnits();
        builder.Property(s => s.PriceLevel).HasConversion<string>()
            .HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.Property(s => s.ClosedReason).HasConversion<string>()
            .HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.OwnsMany(s => s.Seats, seat =>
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
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasAuditColumns();
    }
}
