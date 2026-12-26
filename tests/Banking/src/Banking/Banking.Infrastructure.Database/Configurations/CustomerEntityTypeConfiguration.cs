using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;

namespace Banking.Infrastructure.Database.Configurations;

internal sealed class CustomerEntityTypeConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.Property(c => c.Name).HasMaxLength(StringLengths.Name);
        builder.Property(c => c.OnlineBankingUserId).HasMaxLength(CustomerConstants.OnlineBankingUserIdMaxLength);
        builder.ComplexProperty(c => c.PrimaryAccount, primary =>
        {
            primary.Property(p => p.AccountId).HasColumnName("PrimaryAccountId");
            primary.Property(p => p.OpenedAt).HasColumnName("PrimaryAccountOpenedAt");
        });
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasAuditColumns();
    }
}
