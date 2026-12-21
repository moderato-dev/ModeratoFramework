using Banking.Application.Contracts.Customers;
using Banking.Domain.Shared.Accounts;
using Moderato.Contracts;

namespace Banking.Application.Customers;

public sealed class EligibleCustomersLookupHandler(
    IEligibleCustomersReadStore store
)
{
    public Task<PagedResult<CustomerLookupItem>> HandleAsync(
        EligibleCustomersQuery query,
        CancellationToken cancellationToken) =>
        store.GetEligibleAsync(query, AccountConstants.MaxAccountsPerCustomer, cancellationToken);
}
