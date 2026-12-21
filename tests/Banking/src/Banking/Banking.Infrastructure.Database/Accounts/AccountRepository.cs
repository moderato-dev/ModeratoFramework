using Banking.Domain.Accounts;
using Banking.Domain.Shared;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Banking.Infrastructure.Database.Accounts;

// <snippet:account-repository>
// EF Core maps the aggregate itself (ADR-0050): load tracked, change, SaveAggregateAsync; schema "banking", PascalCase tables and columns.
/// <summary>
/// Accounts in <c>banking.Accounts</c>. One use case = one save: the aggregate, the integration events of its domain events and the
/// audit records commit together (ADR-0021).
/// </summary>
public sealed class AccountRepository(
    BankingDbContext db,
    [FromKeyedServices(BankingNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IAccountRepository
{
    /// <inheritdoc />
    public Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken) =>
        db.Accounts.SingleOrDefaultAsync(a => a.Id == accountId, cancellationToken);   // tracked: SaveAsync saves what changed

    // <snippet-hide> CountOpenAsync
    /// <inheritdoc />
    public Task<int> CountOpenAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        db.Accounts.CountAsync(a => a.CustomerId == customerId && !a.IsClosed, cancellationToken);
    // </snippet-hide>

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(account.DequeueEvents(), outbox, cancellationToken);   // stages integration events
        return await db.SaveAggregateAsync(account, cancellationToken);                       // adds a new one; one SaveChanges, version-guarded
    }
}
// </snippet:account-repository>
