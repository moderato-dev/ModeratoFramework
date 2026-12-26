using Banking.Domain.Accounts;
using Banking.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;

namespace Banking.Infrastructure.Database.Configurations;

internal sealed class TransferEntityTypeConfiguration : IEntityTypeConfiguration<Transfer>
{
    public void Configure(EntityTypeBuilder<Transfer> builder)
    {
        builder.ToTable("Transfers");
        builder.Property(t => t.Amount).HasPrecision(19, 2)
            .HasConversion(amount => amount.Value, value => Amount.FromStorage(value));
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasAuditColumns();
    }
}
