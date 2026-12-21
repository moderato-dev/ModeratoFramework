using Banking.Domain.Accounts.Events;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Domain;
using Moderato.Results;

namespace Banking.Domain.Accounts;

// <snippet:account>
// aggregate: private ctor, factories, a rule returns a Result, Raise an event.
/// <summary>
/// A bank account of one customer. Opening it needs the customer (blocked or not) and the number of accounts the
/// customer already has open; everything after that is the account's own business.
/// </summary>
public sealed class Account : AggregateRoot
{
    // <snippet-hide> private constructor (EF Core binds it), properties with private setters
    private Account(
        AccountId id, CustomerId customerId, AccountName name, decimal balance, WithdrawalLimit withdrawalLimit,
        DateTimeOffset openedAt, bool isClosed, bool isWelcomeBonusPaid, long version)
        : base(version)
    {
        Id = id;
        CustomerId = customerId;
        Name = name;
        Balance = balance;
        WithdrawalLimit = withdrawalLimit;
        OpenedAt = openedAt;
        IsClosed = isClosed;
        IsWelcomeBonusPaid = isWelcomeBonusPaid;
    }

    /// <summary>The ID, known before the account is stored.</summary>
    public AccountId Id { get; private set; }

    /// <summary>The holder.</summary>
    public CustomerId CustomerId { get; private set; }

    /// <summary>The name the holder gave it.</summary>
    public AccountName Name { get; private set; }

    /// <summary>The balance in euro; never negative.</summary>
    public decimal Balance { get; private set; }

    /// <summary>The most the holder can withdraw at once.</summary>
    public WithdrawalLimit WithdrawalLimit { get; private set; }

    /// <summary>When the account was opened.</summary>
    public DateTimeOffset OpenedAt { get; private set; }

    /// <summary>Whether the account is closed: no more money moves or changes.</summary>
    public bool IsClosed { get; private set; }

    /// <summary>Whether the welcome bonus was paid into this account.</summary>
    public bool IsWelcomeBonusPaid { get; private set; }
    // </snippet-hide>

    /// <summary>Opens an account for <paramref name="customer"/>.</summary>
    /// <param name="customer">The holder, loaded in the same use case.</param>
    /// <param name="openAccounts">How many accounts the customer has open now.</param>
    /// <param name="name">The checked name.</param>
    /// <param name="time">The clock: the ID and <see cref="OpenedAt"/>.</param>
    /// <returns>The new account, not stored yet, or the rule it breaks.</returns>
    public static Result<Account, OpenAccountRuleError> Open(
        Customer customer, int openAccounts, AccountName name, TimeProvider time)
    {
        if (customer.IsBlocked)
            return (OpenAccountRuleError)new CustomerErrors.Blocked(customer.Id); // one cast: case → union

        if (openAccounts >= AccountConstants.MaxAccountsPerCustomer)
            return (OpenAccountRuleError)new AccountErrors.MaxReached(
                openAccounts + 1, AccountConstants.MaxAccountsPerCustomer);

        var openedAt = time.GetUtcNow();
        var account = new Account(
            AccountId.New(time), customer.Id, name, 0m, WithdrawalLimit.Default, openedAt,
            isClosed: false, isWelcomeBonusPaid: false, version: 0);
        account.Raise(new AccountOpened(account.Id, customer.Id, name, openedAt, IsFirstAccount: openAccounts == 0));
        return account;
    }

    /// <summary>Deposits money.</summary>
    /// <param name="amount">The checked amount.</param>
    /// <returns>Success, or <see cref="AccountErrors.Closed"/>.</returns>
    public Result<AccountErrors.Closed> Deposit(Amount amount) // no value: Result<TError>
    {
        if (IsClosed)
            return new AccountErrors.Closed(Id); // single error type: no cast

        Balance += amount.Value;
        return Result.Ok();
    }

    // <snippet-hide> Withdraw, Rename, ChangeWithdrawalLimit, Close, PayWelcomeBonus
    /// <summary>Withdraws money: within the balance and the withdrawal limit.</summary>
    /// <param name="amount">The checked amount.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<WithdrawRuleError> Withdraw(Amount amount)
    {
        if (IsClosed)
            return (WithdrawRuleError)new AccountErrors.Closed(Id);

        if (amount.Value > WithdrawalLimit.Value)
            return (WithdrawRuleError)new AccountErrors.WithdrawalLimitExceeded(WithdrawalLimit.Value, amount.Value);

        if (amount.Value > Balance)
            return (WithdrawRuleError)new AccountErrors.InsufficientFunds(Balance, amount.Value);

        Balance -= amount.Value;
        return Result.Ok();
    }

    /// <summary>Renames the account.</summary>
    /// <param name="name">The checked name.</param>
    /// <returns>Success, or <see cref="AccountErrors.Closed"/>.</returns>
    public Result<AccountErrors.Closed> Rename(AccountName name)
    {
        if (IsClosed)
            return new AccountErrors.Closed(Id);

        Name = name;
        return Result.Ok();
    }

    /// <summary>Changes the withdrawal limit.</summary>
    /// <param name="limit">The checked limit.</param>
    /// <returns>Success, or <see cref="AccountErrors.Closed"/>.</returns>
    public Result<AccountErrors.Closed> ChangeWithdrawalLimit(WithdrawalLimit limit)
    {
        if (IsClosed)
            return new AccountErrors.Closed(Id);

        WithdrawalLimit = limit;
        return Result.Ok();
    }

    /// <summary>Closes an empty account; closing a closed account changes nothing.</summary>
    /// <returns>Success, or <see cref="AccountErrors.NotEmpty"/>.</returns>
    public Result<AccountErrors.NotEmpty> Close()
    {
        if (Balance != 0m)
            return new AccountErrors.NotEmpty(Balance);

        IsClosed = true;
        return Result.Ok();
    }

    /// <summary>
    /// Pays the welcome bonus into an open account, once: the job that calls it runs at least once, so a second run
    /// changes nothing. A closed account gets nothing.
    /// </summary>
    public void PayWelcomeBonus()
    {
        if (IsWelcomeBonusPaid || IsClosed)
            return;

        Balance += AccountConstants.WelcomeBonus;
        IsWelcomeBonusPaid = true;
    }
    // </snippet-hide>
}
// </snippet:account>
