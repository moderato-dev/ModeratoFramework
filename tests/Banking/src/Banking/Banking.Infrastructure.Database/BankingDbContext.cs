using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared;
using Banking.Domain.Shared.Customers;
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
/// <summary>
/// The module's DbContext: maps the aggregates directly (ADR-0050); schema <c>banking</c>, typed IDs, one version per
/// aggregate, tenant-owned tables, audit columns, and the framework's outbox, inbox and idempotency tables. The tables
/// are created by the migrations, never by EF Core.
/// </summary>
public sealed class BankingDbContext(
    DbContextOptions<BankingDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    // <snippet-hide> DbSets
    /// <summary>Customers.</summary>
    internal DbSet<Customer> Customers => Set<Customer>();

    /// <summary>Accounts.</summary>
    internal DbSet<Account> Accounts => Set<Account>();
    // </snippet-hide>

    /// <inheritdoc />
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(idCatalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(BankingNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        // <snippet-hide> Customer: the same shape, PrimaryAccount as a complex property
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
