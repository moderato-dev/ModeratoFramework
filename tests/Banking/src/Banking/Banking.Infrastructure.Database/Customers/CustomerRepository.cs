using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Results;

namespace Banking.Infrastructure.Database.Customers;

/// <summary>
/// Customers in <c>banking.Customers</c>; the tenant filter makes another tenant's customer not exist.
/// </summary>
public sealed class CustomerRepository(
    BankingDbContext db
) : ICustomerRepository
{
    /// <inheritdoc />
    public Task<Customer?> GetAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        db.Customers.SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);

    /// <inheritdoc />
    public async Task<CustomerId> AddAsync(Customer customer, CancellationToken cancellationToken)
    {
        var saved = await db.SaveAggregateAsync(customer, cancellationToken);
        return saved.IsSuccess ? customer.Id : throw new InvalidOperationException("A new customer cannot conflict.");
    }

    /// <inheritdoc />
    public Task<Result<ConcurrencyConflictError>> SaveAsync(Customer customer, CancellationToken cancellationToken) =>
        db.SaveAggregateAsync(customer, cancellationToken);
}
