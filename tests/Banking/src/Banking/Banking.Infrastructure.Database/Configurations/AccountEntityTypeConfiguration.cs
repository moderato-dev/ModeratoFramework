using Banking.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;

namespace Banking.Infrastructure.Database.Configurations;

// <snippet:account-entity-type-configuration>
internal sealed class AccountEntityTypeConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");
        builder.Property(a => a.Name).HasMaxLength(StringLengths.Name)
            .HasConversion(name => name.Value, value => AccountName.FromStorage(value));
        builder.Property(a => a.Balance).HasPrecision(19, 2);
        builder.Property(a => a.WithdrawalLimit).HasPrecision(19, 2)
            .HasConversion(limit => limit.Value, value => WithdrawalLimit.FromStorage(value));
        builder.HasIndex(a => a.CustomerId);
        builder.HasVersion();               // AggregateRoot.Version: application-incremented bigint
        builder.IsTenantOwned();            // TenantId column, query filter, save guard
        builder.HasAuditColumns();
    }
}
// </snippet:account-entity-type-configuration>
