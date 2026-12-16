# Example: domain (Banking: customers and accounts)

Source: `tests/Banking/src/Banking/Banking.Domain.Shared`, `Banking.Domain`. Contents: names · IDs · errors · translations · value object · aggregates · ports.
Framework types: the error kinds (`NotFoundError`, `RuleViolationError`, `InvalidError`, …), `Result`, `ConcurrencyConflictError` (`Moderato.Results`), `AggregateRoot`, `IDomainEvent` (`Moderato.Domain`), `[StronglyTypedId]` (`Moderato.StronglyTypedValues`).

<!-- snippet: banking-names customer-id account-id -->
```csharp
// Banking.Domain.Shared/BankingNames.cs — one place for the module names, no string literals; Module keys the outbox, idempotency store, jobs, audit and messages.
public static class BankingNames
{
    public const string Module = "banking";
    public const string Schema = "banking";
    public const string ConnectionStringName = "Banking";
}

// Banking.Domain.Shared/Customers/CustomerId.cs — default: long identity.
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

// Banking.Domain.Shared/Accounts/AccountId.cs — Guid: needed before the insert (Location, event, idempotent replay); SqlServerSequential: clustered key PK_Accounts.
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct AccountId(Guid Value);
```

<!-- snippet: account-name-problem invalid-account-name-error max-accounts-reached-error customer-blocked-error open-account-rule-error block-customer-error -->
```csharp
// Banking.Domain.Shared/Accounts/AccountNameProblem.cs — the reason of an error is an enum; its kebab-case name is a `select` key in the translation.
public enum AccountNameProblem
{
    Empty,
    TooLong,
    InvalidCharacters,
}

// Banking.Domain.Shared/Accounts/InvalidAccountNameError.cs — one sealed record per error, derived from its kind; code = translation key (`<area>.<kebab>`), parameters typed.
public sealed record InvalidAccountNameError(AccountNameProblem Reason) : InvalidError("accounts.name-invalid");

// Banking.Domain.Shared/Accounts/MaxAccountsReachedError.cs
public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");

// Banking.Domain.Shared/Customers/CustomerBlockedError.cs
public sealed record CustomerBlockedError(CustomerId CustomerId) : RuleViolationError("customers.blocked");

// Banking.Domain.Shared/Accounts/OpenAccountRuleError.cs — the aggregate's rules.
public union OpenAccountRuleError(CustomerBlockedError, MaxAccountsReachedError);

// Banking.Domain.Shared/Customers/BlockCustomerError.cs — a use case without a rule error.
public union BlockCustomerError(CustomerNotFoundError, ConcurrencyConflictError);
```

```json
// Banking.Domain.Shared/locales/en.json (base language; nl.json next to it) — a key per error code and audit key
{
  "accounts.name-invalid": "{reason, select, empty {The account name is required.} too-long {The account name is too long.} other {The account name contains characters that are not allowed.}}",
  "@accounts.name-invalid": { "description": "InvalidAccountNameError: 400 on Name." },
  "accounts.max-reached": "A customer can have at most {maximum, plural, one {# open account} other {# open accounts}}.",
  "@accounts.max-reached": { "description": "MaxAccountsReachedError: 422.", "placeholders": { "actual": { "type": "int" }, "maximum": { "type": "int" } } },
  "customers.blocked": "This customer is blocked and cannot open accounts.",
  "audit.accounts.opened": "Opened account {accountName}"
}
```

<!-- snippet: customer-name -->
```csharp
// Banking.Domain/Customers/CustomerName.cs — guard at the edge returns a Result; FromStorage skips the check.
public sealed partial record CustomerName
{
    private CustomerName(string value) => Value = value;

    public string Value { get; }

    public static Result<CustomerName, InvalidCustomerNameError> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return new InvalidCustomerNameError(CustomerNameProblem.Empty);
        if (trimmed.Length > CustomerConstants.NameMaxLength) return new InvalidCustomerNameError(CustomerNameProblem.TooLong);
        if (!NameRegex().IsMatch(trimmed)) return new InvalidCustomerNameError(CustomerNameProblem.InvalidCharacters);
        return new CustomerName(trimmed);
    }

    public static CustomerName FromStorage(string value) => new(value);
    public override string ToString() => Value;

    [GeneratedRegex(CustomerConstants.NamePattern)]
    private static partial Regex NameRegex();
}
```

<!-- snippet: account account-opened account-repository-port -->
```csharp
// Banking.Domain/Accounts/Account.cs — aggregate: private ctor, factories, a rule returns a Result, Raise an event.
public sealed class Account : AggregateRoot
{
    // … private constructor, properties with private setters

    public static Result<Account, OpenAccountRuleError> Open(Customer customer, int openAccounts, AccountName name, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(time);
        if (customer.IsBlocked)
            return (OpenAccountRuleError)new CustomerBlockedError(customer.Id); // one cast: case → union
        if (openAccounts >= AccountConstants.MaxAccountsPerCustomer)
            return (OpenAccountRuleError)new MaxAccountsReachedError(openAccounts + 1, AccountConstants.MaxAccountsPerCustomer);

        var openedAt = time.GetUtcNow();
        var account = new Account(
            AccountId.New(time), customer.Id, name, 0m, WithdrawalLimit.Default, openedAt, isClosed: false, isWelcomeBonusPaid: false, version: 0);
        account.Raise(new AccountOpened(account.Id, customer.Id, name, openedAt, IsFirstAccount: openAccounts == 0));
        return account;
    }

    public static Account FromStorage(
        AccountId id, CustomerId customerId, AccountName name, decimal balance, WithdrawalLimit withdrawalLimit,
        DateTimeOffset openedAt, bool isClosed, bool isWelcomeBonusPaid, long version) =>
        new(id, customerId, name, balance, withdrawalLimit, openedAt, isClosed, isWelcomeBonusPaid, version);

    public Result<AccountClosedError> Deposit(Amount amount) // no value: Result<TError>
    {
        if (IsClosed) return new AccountClosedError(Id); // single error type: no cast
        Balance += amount.Value;
        return Result.Ok();
    }

    // … Withdraw, Rename, ChangeWithdrawalLimit, Close, PayWelcomeBonus
}

// Banking.Domain/Accounts/AccountOpened.cs — domain event: stays in the module.
public sealed record AccountOpened(AccountId AccountId, CustomerId CustomerId, AccountName Name, DateTimeOffset OpenedAt, bool IsFirstAccount)
    : IDomainEvent;

// Banking.Domain/Accounts/IAccountRepository.cs — port: whole aggregates, no IQueryable.
public interface IAccountRepository
{
    Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken);
    Task<int> CountOpenAsync(CustomerId customerId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken);
}
```
