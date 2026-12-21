using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Results;

namespace Banking.Domain.Accounts;

// <snippet:account-repository-port>
// port: whole aggregates, no IQueryable.
public interface IAccountRepository
{
    Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken);
    Task<int> CountOpenAsync(CustomerId customerId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken);
}
// </snippet:account-repository-port>
