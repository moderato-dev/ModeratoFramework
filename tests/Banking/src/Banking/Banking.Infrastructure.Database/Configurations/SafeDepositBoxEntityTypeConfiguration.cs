using Banking.Application.Contracts.Branches;
using Banking.Domain.SafeDepositBoxes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;

namespace Banking.Infrastructure.Database.Configurations;

// <snippet:unit-owned-mapping>
internal sealed class SafeDepositBoxEntityTypeConfiguration : IEntityTypeConfiguration<SafeDepositBox>
{
    public void Configure(EntityTypeBuilder<SafeDepositBox> builder)
    {
        builder.ToTable("SafeDepositBoxes");
        builder.IsTenantOwned();
        builder.IsOwnedBy<Branch>()                 // BranchId column, query filter, save guard
            .WithHigherUnitsUpTo<Region>();     // optional: RegionId too, for lists over a region
        builder.HasVersion();
        builder.HasAuditColumns();
    }
}
// </snippet:unit-owned-mapping>
