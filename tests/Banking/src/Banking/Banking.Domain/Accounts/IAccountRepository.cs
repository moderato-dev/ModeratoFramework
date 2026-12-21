using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Results;

namespace Banking.Domain.Accounts;

// <snippet:account-repository-port>
// port: whole aggregates, no IQueryable.
/// <summary>
/// Stores accounts: whole aggregates, fully materialized, within the current tenant. Saving publishes their events.
/// </summary>
public interface IAccountRepository
{
    /// <summary>Loads an account of the current tenant.</summary>
    /// <param name="accountId">The ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The account, or <see langword="null"/> when none (also another tenant's).</returns>
    Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken);

    /// <summary>Counts a customer's open accounts, for <see cref="Account.Open"/>.</summary>
    /// <param name="customerId">The customer.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The number of open accounts.</returns>
    Task<int> CountOpenAsync(CustomerId customerId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a new or changed account and its events in one transaction, guarded by the version it was loaded with.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict when someone saved it since it was loaded.</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken);
}
// </snippet:account-repository-port>
