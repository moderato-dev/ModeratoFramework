using Banking.Application.Contracts.Accounts.Queries;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed record ListCustomerAccountsQuery(
    CustomerId CustomerId,
    CustomerAccountsQuery Page
) : IQuery<Result<PagedResult<AccountListItem>, CustomerErrors.NotFound>>;

public sealed class CustomerAccountsHandler(
    ICustomerAccountsReadStore store
) : IQueryHandler<ListCustomerAccountsQuery, Result<PagedResult<AccountListItem>, CustomerErrors.NotFound>>
{
    public async Task<Result<PagedResult<AccountListItem>, CustomerErrors.NotFound>> HandleAsync(
        ListCustomerAccountsQuery query,
        CancellationToken cancellationToken) =>
        await store.GetAsync(query.CustomerId, query.Page, cancellationToken) is { } page
            ? page
            : new CustomerErrors.NotFound(query.CustomerId);
}
