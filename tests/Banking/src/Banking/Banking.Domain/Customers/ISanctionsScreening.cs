using Banking.Domain.Shared.Customers;

namespace Banking.Domain.Customers;

public interface ISanctionsScreening
{
    Task<bool> IsListedAsync(CustomerName name, CancellationToken cancellationToken);
}
