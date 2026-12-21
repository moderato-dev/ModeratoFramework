using Banking.Application.Contracts.Customers;
using Moderato.Contracts;

namespace Banking.Application.Customers;

/// <summary>Reads the eligible-customer lookup straight from the database (no aggregates).</summary>
public interface IEligibleCustomersReadStore
{
    /// <summary>
    /// A page of the current tenant's customers that are not blocked and have fewer than <paramref name="maximum"/>
    /// open accounts.
    /// </summary>
    /// <param name="query">Search and paging.</param>
    /// <param name="maximum">The maximum of open accounts: the same constant as the aggregate's rule.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page, sorted by name, then ID.</returns>
    Task<PagedResult<CustomerLookupItem>> GetEligibleAsync(
        EligibleCustomersQuery query,
        int maximum,
        CancellationToken cancellationToken);
}
