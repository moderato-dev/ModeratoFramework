using Banking.Application.Contracts.Customers;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Results;

namespace Banking.Application.Customers;

/// <summary>Blocks a customer: no new accounts.</summary>
public sealed class BlockCustomerHandler(
    ICustomerRepository customers
)
{
    /// <summary>Blocks the customer.</summary>
    /// <param name="customerId">The ID.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The blocked customer, or why it failed.</returns>
    public async Task<Result<CustomerResponse, BlockCustomerError>> HandleAsync(
        CustomerId customerId,
        CancellationToken cancellationToken)
    {
        var customer = await customers.GetAsync(customerId, cancellationToken);
        if (customer is null)
            return (BlockCustomerError)new CustomerErrors.NotFound(customerId);

        customer.Block();
        var saved = await customers.SaveAsync(customer, cancellationToken);
        if (saved.IsFailure)
            return (BlockCustomerError)saved.Error;

        return customer.ToResponse();
    }
}
