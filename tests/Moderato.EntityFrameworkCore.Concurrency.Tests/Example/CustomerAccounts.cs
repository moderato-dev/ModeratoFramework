using Moderato.Domain;
using Moderato.StronglyTypedValues;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Example;

// Domain.Shared
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

[StronglyTypedId(GuidKind.V7)]
public readonly partial record struct AccountId(Guid Value);

/// <summary>The aggregate: knows nothing about tenants, rows or EF Core.</summary>
public sealed class CustomerAccounts : AggregateRoot
{
    private readonly Dictionary<AccountId, string> _accounts;

    public CustomerAccounts(CustomerId customerId, IReadOnlyDictionary<AccountId, string> accounts, long version)
        : base(version)
    {
        CustomerId = customerId;
        _accounts = new(accounts);
    }

    public CustomerId CustomerId { get; }

    public IReadOnlyDictionary<AccountId, string> Accounts => _accounts;

    public AccountId OpenAccount(string name, TimeProvider time)
    {
        // Guid v7: the ID is needed before saving
        var accountId = new AccountId(Guid.CreateVersion7(time.GetUtcNow()));
        _accounts.Add(accountId, name);
        return accountId;
    }
}
