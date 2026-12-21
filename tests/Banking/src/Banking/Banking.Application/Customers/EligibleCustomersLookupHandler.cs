using Banking.Application.Contracts.Customers;
using Banking.Domain.Shared.Accounts;
using Moderato.Contracts;

namespace Banking.Application.Customers;

/// <summary>
/// The lookup behind "open an account": the same rule as <c>Account.Open</c>, as a query. The write checks again.
/// </summary>
public sealed class EligibleCustomersLookupHandler(
    IEligibleCustomersReadStore store
)
{
    /// <summary>Reads a page.</summary>
    /// <param name="query">Search and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page, sorted by name, then ID.</returns>
    public Task<PagedResult<CustomerLookupItem>> HandleAsync(
        EligibleCustomersQuery query,
        CancellationToken cancellationToken) =>
        store.GetEligibleAsync(query, AccountConstants.MaxAccountsPerCustomer, cancellationToken);
}
