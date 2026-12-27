using Banking.Application.Accounts;
using Banking.Application.Contracts.Customers.Queries;
using Banking.Application.Contracts.Customers.Responses;
using Microsoft.Extensions.Options;
using Moderato.Contracts;

namespace Banking.Application.Customers;

public sealed class EligibleCustomersLookupHandler(
    IEligibleCustomersReadStore store,
    IOptionsSnapshot<AccountLimitSettings> limits
) : IQueryHandler<EligibleCustomersQuery, PagedResult<CustomerLookupItem>>
{
    public Task<PagedResult<CustomerLookupItem>> HandleAsync(
        EligibleCustomersQuery query,
        CancellationToken cancellationToken) =>
        store.GetEligibleAsync(query, limits.Value.MaxAccountsPerCustomer, cancellationToken);
}
