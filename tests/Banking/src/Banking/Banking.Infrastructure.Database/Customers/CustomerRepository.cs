using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Results;

namespace Banking.Infrastructure.Database.Customers;

/// <summary>Customers in <c>banking.Customers</c>; the tenant filter makes another tenant's customer not exist.</summary>
public sealed class CustomerRepository(BankingDbContext db) : ICustomerRepository
{
    /// <inheritdoc />
    public async Task<Customer?> GetAsync(CustomerId customerId, CancellationToken cancellationToken)
    {
        var row = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<CustomerId> AddAsync(Customer customer, CancellationToken cancellationToken)
    {
        var row = new CustomerRow();
        row.ApplyFrom(customer);
        db.Customers.Add(row);
        var saved = await db.SaveAggregateAsync(row, customer, cancellationToken);
        return saved.IsSuccess ? row.Id : throw new InvalidOperationException("A new customer cannot conflict.");
    }

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Customer customer, CancellationToken cancellationToken)
    {
        var row = await db.Customers.SingleOrDefaultAsync(c => c.Id == customer.Id, cancellationToken);
        if (row is null) return new ConcurrencyConflictError();   // deleted since it was loaded
        row.ApplyFrom(customer);
        return await db.SaveAggregateAsync(row, customer, cancellationToken);
    }
}
