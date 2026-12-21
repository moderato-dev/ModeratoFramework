using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Contracts;

namespace Banking.Application.Accounts;

/// <summary>Reads a customer's accounts straight from the database (no aggregates).</summary>
public interface ICustomerAccountsReadStore
{
    /// <summary>A page of the customer's accounts, oldest first.</summary>
    /// <param name="customerId">The customer.</param>
    /// <param name="query">Filter and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page, or <see langword="null"/> when the current tenant has no such customer.</returns>
    Task<PagedResult<AccountListItem>?> GetAsync(
        CustomerId customerId,
        CustomerAccountsQuery query,
        CancellationToken cancellationToken);
}
