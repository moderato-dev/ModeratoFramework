using Banking.Domain.Shared.Customers;
using Moderato.Results;

namespace Banking.Domain.Customers;

public interface ICustomerRepository
{
    Task<Customer?> GetAsync(CustomerId customerId, CancellationToken cancellationToken);
    Task<CustomerId> AddAsync(Customer customer, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Customer customer, CancellationToken cancellationToken);
}
