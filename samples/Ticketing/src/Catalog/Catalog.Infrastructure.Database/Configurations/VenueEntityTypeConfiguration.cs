using Catalog.Application.Contracts.Venues;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;

namespace Catalog.Infrastructure.Database.Configurations;

internal sealed class VenueEntityTypeConfiguration : IEntityTypeConfiguration<Venue>
{
    public void Configure(EntityTypeBuilder<Venue> builder) =>
        builder.ToTable("Venues").IsUnit().IsTenantOwned();
}
