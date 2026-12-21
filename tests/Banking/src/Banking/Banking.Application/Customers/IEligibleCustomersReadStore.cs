using Banking.Application.Contracts.Customers;
using Moderato.Contracts;

namespace Banking.Application.Customers;

public interface IEligibleCustomersReadStore
{
    Task<PagedResult<CustomerLookupItem>> GetEligibleAsync(
        EligibleCustomersQuery query,
        int maximum,
        CancellationToken cancellationToken);
}
