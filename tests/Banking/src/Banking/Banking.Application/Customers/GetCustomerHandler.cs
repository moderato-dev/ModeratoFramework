using Banking.Application.Contracts.Customers;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Results;

namespace Banking.Application.Customers;

public sealed class GetCustomerHandler(
    ICustomerRepository customers
)
{
    public async Task<Result<CustomerResponse, CustomerErrors.NotFound>> HandleAsync(
        CustomerId customerId,
        CancellationToken cancellationToken) =>
        await customers.GetAsync(customerId, cancellationToken) is { } customer
            ? customer.ToResponse()
            : new CustomerErrors.NotFound(customerId);
}
