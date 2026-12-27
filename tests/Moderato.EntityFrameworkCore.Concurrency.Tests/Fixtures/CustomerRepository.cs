using Microsoft.EntityFrameworkCore;
using Moderato.Results;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;

/// <summary>
/// The repository shape of the skill example: whole aggregate in, <c>Result&lt;ConcurrencyConflictError&gt;</c> out.
/// </summary>
public sealed class CustomerRepository(
    CrmDbContext db
)
{
    public async Task<Customer?> GetAsync(long customerId, CancellationToken cancellationToken)
    {
        var row = await db.Customers.AsNoTracking().Include(c => c.Addresses)
            .SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);
        return row?.ToDomain();
    }

    public async Task<Result<long, ConcurrencyConflictError>> AddAsync(
        Customer customer,
        CancellationToken cancellationToken)
    {
        var row = CustomerRow.From(customer);
        db.Customers.Add(row);

        var saved = await db.SaveAggregateAsync(row, customer, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return row.Id;
    }

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        Customer customer,
        CancellationToken cancellationToken)
    {
        var row = await db.Customers.Include(c => c.Addresses).SingleAsync(c => c.Id == customer.Id, cancellationToken);
        row.ApplyFrom(customer);

        return await db.SaveAggregateAsync(row, customer, cancellationToken);
    }

    public async Task<Result<ConcurrencyConflictError>> DeleteAsync(
        Customer customer,
        CancellationToken cancellationToken)
    {
        var row = await db.Customers.Include(c => c.Addresses).SingleOrDefaultAsync(
            c => c.Id == customer.Id,
            cancellationToken);
        if (row is null)
            return new ConcurrencyConflictError();

        db.Customers.Remove(row);

        return await db.SaveAggregateAsync(row, customer, cancellationToken);
    }
}
