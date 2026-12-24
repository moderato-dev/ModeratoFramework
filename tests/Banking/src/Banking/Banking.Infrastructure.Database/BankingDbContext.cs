using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
using Moderato.MultiTenancy.Abstractions;
using Moderato.StronglyTypedValues;

namespace Banking.Infrastructure.Database;

// <snippet:banking-db-context>
public sealed class BankingDbContext(
    DbContextOptions<BankingDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    // <snippet-hide> DbSets
    internal DbSet<Customer> Customers => Set<Customer>();
    internal DbSet<Account> Accounts => Set<Account>();
    internal DbSet<Transfer> Transfers => Set<Transfer>();
    // </snippet-hide>

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(idCatalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(BankingNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        // <snippet-hide> Customer (PrimaryAccount as a complex property) and Transfer: the same shape
        modelBuilder.Entity<Customer>(customer =>
        {
            customer.ToTable("Customers");
            customer.Property(c => c.Name).HasMaxLength(StringLengths.Name);
            customer.Property(c => c.OnlineBankingUserId).HasMaxLength(CustomerConstants.OnlineBankingUserIdMaxLength);
            customer.ComplexProperty(c => c.PrimaryAccount, primary =>
            {
                primary.Property(p => p.AccountId).HasColumnName("PrimaryAccountId");
                primary.Property(p => p.OpenedAt).HasColumnName("PrimaryAccountOpenedAt");
            });
            customer.HasVersion();
            customer.IsTenantOwned();
            customer.HasAuditColumns();
        });
        modelBuilder.Entity<Transfer>(transfer =>
        {
            transfer.ToTable("Transfers");
            transfer.Property(t => t.Amount).HasPrecision(19, 2)
                .HasConversion(amount => amount.Value, value => Amount.FromStorage(value));
            transfer.Property(t => t.Status).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
            transfer.HasVersion();
            transfer.IsTenantOwned();
            transfer.HasAuditColumns();
        });
        // </snippet-hide>
        modelBuilder.Entity<Account>(account =>
        {
            account.ToTable("Accounts");
            account.Property(a => a.Name).HasMaxLength(StringLengths.Name)
                .HasConversion(name => name.Value, value => AccountName.FromStorage(value));
            account.Property(a => a.Balance).HasPrecision(19, 2);
            account.Property(a => a.WithdrawalLimit).HasPrecision(19, 2)
                .HasConversion(limit => limit.Value, value => WithdrawalLimit.FromStorage(value));
            account.HasIndex(a => a.CustomerId);
            account.HasVersion();               // AggregateRoot.Version: application-incremented bigint
            account.IsTenantOwned();            // TenantId column, query filter, save guard
            account.HasAuditColumns();
        });
    }
}
// </snippet:banking-db-context>
