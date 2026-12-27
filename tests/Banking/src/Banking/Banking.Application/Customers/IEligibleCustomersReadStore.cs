using Banking.Application.Contracts.Customers.Queries;
using Banking.Application.Contracts.Customers.Responses;
using Moderato.Contracts;

namespace Banking.Application.Customers;

public interface IEligibleCustomersReadStore
{
    Task<PagedResult<CustomerLookupItem>> GetEligibleAsync(
        EligibleCustomersQuery query,
        int maximum,
        CancellationToken cancellationToken);
}
