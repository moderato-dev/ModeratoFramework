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
// the storage row (AccountRow, internal) is separate from the aggregate; schema "banking", PascalCase tables and columns.
/// <summary>
/// Accounts in <c>banking.Accounts</c>. One use case = one save: the row, the integration events of its domain events and the
/// audit records commit together (ADR-0021).
/// </summary>
public sealed class AccountRepository(
    BankingDbContext db, [FromKeyedServices(BankingNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IAccountRepository
{
    /// <inheritdoc />
    public async Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var row = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == accountId, cancellationToken);
        return row?.ToDomain();
    }

    // <snippet-hide> CountOpenAsync
    /// <inheritdoc />
    public Task<int> CountOpenAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        db.Accounts.CountAsync(a => a.CustomerId == customerId && !a.IsClosed, cancellationToken);
    // </snippet-hide>

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
    {
        var row = await db.Accounts.SingleOrDefaultAsync(a => a.Id == account.Id, cancellationToken);
        if (row is null)
        {
            if (account.Version != 0) return new ConcurrencyConflictError();   // deleted since it was loaded
            row = new AccountRow { Id = account.Id };
            db.Accounts.Add(row);
        }

        row.ApplyFrom(account);
        await dispatcher.DispatchAsync(account.DequeueEvents(), outbox, cancellationToken);   // stages integration events
        return await db.SaveAggregateAsync(row, account, cancellationToken);                  // one SaveChanges, version-guarded
    }
}
// </snippet:account-repository>
