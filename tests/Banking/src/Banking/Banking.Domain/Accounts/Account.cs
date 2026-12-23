using Banking.Domain.Accounts.Events;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Banking.Domain.Shared.Transfers;
using Moderato.Domain;
using Moderato.Results;

namespace Banking.Domain.Accounts;

// <snippet:account>
// aggregate: private ctor, factories, a rule returns a Result, Raise an event.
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

    public AccountId Id { get; private set; }

    public CustomerId CustomerId { get; private set; }

    public AccountName Name { get; private set; }

    public decimal Balance { get; private set; }

    public WithdrawalLimit WithdrawalLimit { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public bool IsClosed { get; private set; }

    public bool IsWelcomeBonusPaid { get; private set; }
    // </snippet-hide>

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

    public Result<AccountErrors.Closed> Deposit(Amount amount) // no value: Result<TError>
    {
        if (IsClosed)
            return new AccountErrors.Closed(Id); // single error type: no cast

        Balance += amount.Value;
        return Result.Ok();
    }

    // <snippet-hide> Withdraw, Rename, ChangeWithdrawalLimit, Close, PayWelcomeBonus, BookTransferEntry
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

    public Result<AccountErrors.Closed> Rename(AccountName name)
    {
        if (IsClosed)
            return new AccountErrors.Closed(Id);

        Name = name;
        return Result.Ok();
    }

    public Result<AccountErrors.Closed> ChangeWithdrawalLimit(WithdrawalLimit limit)
    {
        if (IsClosed)
            return new AccountErrors.Closed(Id);

        WithdrawalLimit = limit;
        return Result.Ok();
    }

    public Result<AccountErrors.NotEmpty> Close()
    {
        if (Balance != 0m)
            return new AccountErrors.NotEmpty(Balance);

        IsClosed = true;
        return Result.Ok();
    }

    public void PayWelcomeBonus()
    {
        if (IsWelcomeBonusPaid || IsClosed)
            return;

        Balance += AccountConstants.WelcomeBonus;
        IsWelcomeBonusPaid = true;
    }

    // Always answers, also when it refuses: the transfer waits for it.
    public void BookTransferEntry(TransferId transferId, TransferEntry entry, Amount amount)
    {
        var isBooked = entry == TransferEntry.Withdrawal ? Withdraw(amount).IsSuccess : Deposit(amount).IsSuccess;
        Raise(new TransferEntryAnswered(transferId, entry, isBooked));
    }
    // </snippet-hide>
}
// </snippet:account>
