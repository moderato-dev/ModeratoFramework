using Banking.Application.Contracts.Branches;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.SafeDepositBoxes;
using Banking.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Units;

namespace Banking.Infrastructure.Database;

// <snippet:unit-mapping>
public sealed partial class BankingDbContext : IUnitIsolatedDbContext
{
    public UnitIsolation UnitIsolation { get; } = new(unitContext);

    private static void MapUnits(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Region>().ToTable("Regions").IsUnit().IsTenantOwned();
        modelBuilder.Entity<Branch>().ToTable("Branches").IsUnit().IsTenantOwned();
        modelBuilder.Entity<SafeDepositBox>(box =>
        {
            box.ToTable("SafeDepositBoxes");
            box.IsTenantOwned();
            box.IsOwnedBy<Branch>()                 // BranchId column, query filter, save guard
                .WithHigherUnitsUpTo<Region>();     // optional: RegionId too, for lists over a region
            box.HasVersion();
            box.HasAuditColumns();
        });
        modelBuilder.Entity<Customer>().IsSharedAcrossUnits();   // the same in every branch
        // <snippet-hide> Account, Transfer: the same
        modelBuilder.Entity<Account>().IsSharedAcrossUnits();
        modelBuilder.Entity<Transfer>().IsSharedAcrossUnits();
        // </snippet-hide>
    }
}
// </snippet:unit-mapping>
