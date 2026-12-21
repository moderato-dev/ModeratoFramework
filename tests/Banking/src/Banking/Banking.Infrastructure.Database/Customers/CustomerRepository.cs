using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Results;

namespace Banking.Infrastructure.Database.Customers;

public sealed class CustomerRepository(
    BankingDbContext db
) : ICustomerRepository
{
    public Task<Customer?> GetAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        db.Customers.SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);

    public async Task<CustomerId> AddAsync(Customer customer, CancellationToken cancellationToken)
    {
        var saved = await db.SaveAggregateAsync(customer, cancellationToken);
        return saved.IsSuccess ? customer.Id : throw new InvalidOperationException("A new customer cannot conflict.");
    }

    public Task<Result<ConcurrencyConflictError>> SaveAsync(Customer customer, CancellationToken cancellationToken) =>
        db.SaveAggregateAsync(customer, cancellationToken);
}
