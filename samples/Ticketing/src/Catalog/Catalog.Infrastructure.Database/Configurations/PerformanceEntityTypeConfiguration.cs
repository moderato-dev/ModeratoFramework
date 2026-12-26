using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;

namespace Catalog.Infrastructure.Database.Configurations;

internal sealed class PerformanceEntityTypeConfiguration : IEntityTypeConfiguration<Performance>
{
    public void Configure(EntityTypeBuilder<Performance> builder)
    {
        builder.ToTable("Performances");
        builder.IsSharedAcrossUnits();
        builder.Property(p => p.Title).HasMaxLength(StringLengths.Name)
            .HasConversion(title => title.Value, value => PerformanceTitle.FromStorage(value));
        builder.ComplexProperty(p => p.Times, times =>
        {
            times.Property(t => t.Start).HasColumnName("StartsAt");
            times.Property(t => t.End).HasColumnName("EndsAt");
        });
        builder.Property(p => p.State).HasConversion<string>()
            .HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.Ignore(p => p.PriceList);
        builder.OwnsMany(p => p.Prices, price =>
        {
            price.ToTable("PerformancePrices");
            price.WithOwner().HasForeignKey("PerformanceId");
            price.Property(p => p.ZoneName).HasColumnName("Zone").HasMaxLength(HallConstants.ZoneNameMaxLength);
            price.Property(p => p.TicketType).HasConversion<string>()
                .HasMaxLength(StringLengths.Code).IsUnicode(false);
            price.IsTenantOwned();
            price.HasAuditColumns();
        });
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasAuditColumns();
    }
}
