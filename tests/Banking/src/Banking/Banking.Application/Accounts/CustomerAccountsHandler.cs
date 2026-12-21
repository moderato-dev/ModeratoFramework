using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed class CustomerAccountsHandler(
    ICustomerAccountsReadStore store
)
{
    public async Task<Result<PagedResult<AccountListItem>, CustomerErrors.NotFound>> HandleAsync(
        CustomerId customerId, CustomerAccountsQuery query, CancellationToken cancellationToken) =>
        await store.GetAsync(customerId, query, cancellationToken) is { } page
            ? page
            : new CustomerErrors.NotFound(customerId);
}
