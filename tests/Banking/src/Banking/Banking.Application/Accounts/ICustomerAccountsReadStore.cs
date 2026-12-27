using Banking.Application.Contracts.Accounts.Queries;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Shared.Customers;
using Moderato.Contracts;

namespace Banking.Application.Accounts;

public interface ICustomerAccountsReadStore
{
    Task<PagedResult<AccountListItem>?> GetAsync(
        CustomerId customerId,
        CustomerAccountsQuery query,
        CancellationToken cancellationToken);
}
