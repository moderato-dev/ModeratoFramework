using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

/// <summary>Lists a customer's accounts.</summary>
public sealed class CustomerAccountsHandler(
    ICustomerAccountsReadStore store
)
{
    /// <summary>Reads a page.</summary>
    /// <param name="customerId">The customer.</param>
    /// <param name="query">Filter and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page, or <see cref="CustomerErrors.NotFound"/>.</returns>
    public async Task<Result<PagedResult<AccountListItem>, CustomerErrors.NotFound>> HandleAsync(
        CustomerId customerId, CustomerAccountsQuery query, CancellationToken cancellationToken) =>
        await store.GetAsync(customerId, query, cancellationToken) is { } page
            ? page
            : new CustomerErrors.NotFound(customerId);
}
