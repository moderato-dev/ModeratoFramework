using Microsoft.EntityFrameworkCore;
using Moderato.Results;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Example;

/// <summary>
/// The skill example's repository: typed IDs in LINQ, the tenant filter implicit, the version checked on save.
/// </summary>
public sealed class CustomerAccountsRepository(
    BankingDbContext db
)
{
    public async Task<CustomerAccounts?> GetAsync(CustomerId customerId, CancellationToken cancellationToken)
    {
        var row = await db.Customers.AsNoTracking().Include(c => c.Accounts)
            .SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);
        return row?.ToDomain();
    }

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        CustomerAccounts customer,
        CancellationToken cancellationToken)
    {
        var row = await db.Customers.Include(c => c.Accounts)
            .SingleOrDefaultAsync(c => c.Id == customer.CustomerId, cancellationToken);
        if (row is null)
            return new ConcurrencyConflictError();   // deleted since it was loaded

        row.ApplyFrom(customer);
        // outbox.AddRange(customer.DequeueEvents());   same SaveChanges: events and audit records commit with the rows

        return await db.SaveAggregateAsync(row, customer, cancellationToken);
    }
}
