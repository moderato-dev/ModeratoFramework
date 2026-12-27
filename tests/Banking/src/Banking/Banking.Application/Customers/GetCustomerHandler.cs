using Banking.Application.Contracts.Customers;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Customers;

public sealed record GetCustomerQuery(
    CustomerId CustomerId
) : IQuery<Result<CustomerResponse, CustomerErrors.NotFound>>;

public sealed class GetCustomerHandler(
    ICustomerRepository customers
) : IQueryHandler<GetCustomerQuery, Result<CustomerResponse, CustomerErrors.NotFound>>
{
    public async Task<Result<CustomerResponse, CustomerErrors.NotFound>> HandleAsync(
        GetCustomerQuery query,
        CancellationToken cancellationToken) =>
        await customers.GetAsync(query.CustomerId, cancellationToken) is { } customer
            ? customer.ToResponse()
            : new CustomerErrors.NotFound(query.CustomerId);
}
