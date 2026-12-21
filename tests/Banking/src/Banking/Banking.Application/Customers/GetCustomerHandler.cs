using Banking.Application.Contracts.Customers;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Results;

namespace Banking.Application.Customers;

/// <summary>Reads a customer of the current tenant.</summary>
public sealed class GetCustomerHandler(
    ICustomerRepository customers
)
{
    /// <summary>Reads the customer.</summary>
    /// <param name="customerId">The ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The customer, or <see cref="CustomerErrors.NotFound"/> (also for another tenant's).</returns>
    public async Task<Result<CustomerResponse, CustomerErrors.NotFound>> HandleAsync(
        CustomerId customerId,
        CancellationToken cancellationToken) =>
        await customers.GetAsync(customerId, cancellationToken) is { } customer
            ? customer.ToResponse()
            : new CustomerErrors.NotFound(customerId);
}
