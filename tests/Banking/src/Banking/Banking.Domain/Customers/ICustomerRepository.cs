using Banking.Domain.Shared.Customers;
using Moderato.Results;

namespace Banking.Domain.Customers;

/// <summary>Stores customers: whole aggregates, fully materialized, within the current tenant.</summary>
public interface ICustomerRepository
{
    /// <summary>Loads a customer of the current tenant.</summary>
    /// <param name="customerId">The ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The customer, or <see langword="null"/> when none (also another tenant's).</returns>
    Task<Customer?> GetAsync(CustomerId customerId, CancellationToken cancellationToken);

    /// <summary>Stores a new customer.</summary>
    /// <param name="customer">The registered customer.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>The ID the database assigned.</returns>
    Task<CustomerId> AddAsync(Customer customer, CancellationToken cancellationToken);

    /// <summary>Stores a changed customer, guarded by the version it was loaded with.</summary>
    /// <param name="customer">The changed customer.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict when someone saved it since it was loaded.</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(Customer customer, CancellationToken cancellationToken);
}
