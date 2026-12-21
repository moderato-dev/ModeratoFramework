using System.Collections.Concurrent;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;
using Moderato.Testing;

namespace Banking.IntegrationTests.Fixtures;

// <snippet:concurrent-writes>
// app fixture code: the next save of a named account first saves a concurrent change in another scope; deterministic.
/// <summary>Accounts that get one concurrent change saved between the next use case's load and its save.</summary>
public sealed class ConcurrentWrites
{
    private readonly ConcurrentDictionary<AccountId, bool> _accounts = new();

    public void Before(AccountId accountId) => _accounts[accountId] = true;

    internal bool TryTake(AccountId accountId) => _accounts.TryRemove(accountId, out _);
}

/// <summary>
/// Decorates the real repository: when <see cref="ConcurrentWrites"/> names the account, another scope deposits one
/// cent and saves first, so this save is stale. Deterministic: no timing, no parallel requests.
/// </summary>
internal sealed class InterleavingAccountRepository(
    IAccountRepository inner,
    IServiceScopeFactory scopes,
    ITenantContext tenant,
    ConcurrentWrites writes
) : IAccountRepository
{
    // <snippet-hide> GetAsync and CountOpenAsync forward to inner
    public Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken) =>
        inner.GetAsync(accountId, cancellationToken);

    public Task<int> CountOpenAsync(
        Banking.Domain.Shared.Customers.CustomerId customerId,
        CancellationToken cancellationToken) =>
        inner.CountOpenAsync(customerId, cancellationToken);
    // </snippet-hide>

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
    {
        if (writes.TryTake(account.Id))
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant.TenantId!.Value);
            var other = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
            var concurrent = await other.GetAsync(account.Id, cancellationToken) ?? throw new InvalidOperationException(
                "No account to change.");
            concurrent.Deposit(Amount.Create(0.01m).AssertSuccess()).AssertSuccess();
            (await other.SaveAsync(concurrent, cancellationToken)).AssertSuccess();
        }

        return await inner.SaveAsync(account, cancellationToken);
    }
}
// </snippet:concurrent-writes>
