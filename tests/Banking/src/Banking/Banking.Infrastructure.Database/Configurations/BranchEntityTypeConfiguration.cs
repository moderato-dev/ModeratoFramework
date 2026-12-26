using Banking.Application.Contracts.Branches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;

namespace Banking.Infrastructure.Database.Configurations;

// <snippet:unit-type-mapping>
internal sealed class BranchEntityTypeConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder) =>
        builder.ToTable("Branches").IsUnit().IsTenantOwned();   // a unit type itself
}
// </snippet:unit-type-mapping>
