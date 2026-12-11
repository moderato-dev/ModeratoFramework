# Example: domain (Banking: customers and accounts)

Source: `tests/Banking/src/Banking/Banking.Domain.Shared`, `Banking.Domain`. Contents: names · IDs · errors · translations · value object · aggregates · ports.
Framework types: `DomainError`, `Result`, `ConcurrencyConflictError` (`Moderato.Results`), `AggregateRoot`, `IDomainEvent` (`Moderato.Domain`), `[Id]` (`Moderato.Ids`).

```csharp
// Banking.Domain.Shared/BankingNames.cs — one place, no string literals
public static class BankingNames
{
    public const string Module = "banking";            // IModule.Name: keys outbox, idempotency store, jobs, audit, messages
    public const string Schema = "banking";
    public const string ConnectionStringName = "Banking";
}

// Banking.Domain.Shared/Customers/CustomerId.cs — default: long identity
[Id]
public readonly partial record struct CustomerId(long Value);

// Banking.Domain.Shared/Accounts/AccountId.cs — Guid v7: needed before the insert (Location, event, idempotent replay)
[Id]
public readonly partial record struct AccountId(Guid Value)
{
    public static AccountId New(TimeProvider time) => new(Guid.CreateVersion7(time.GetUtcNow()));
}
```

```csharp
// Banking.Domain.Shared/Accounts/AccountNameProblem.cs — the reason of an error is an enum; its kebab-case name is a `select` key
public enum AccountNameProblem { Empty, TooLong, InvalidCharacters }

// One sealed record per error; code = translation key (`<area>.<kebab>`), parameters typed
public sealed record InvalidAccountNameError(AccountNameProblem Reason) : DomainError("accounts.name-invalid");
public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");
public sealed record CustomerBlockedError(CustomerId CustomerId) : DomainError("customers.blocked");

// Aggregate rule union and use-case union with the widening operator: results-and-errors.md
public union OpenAccountRuleError(CustomerBlockedError, MaxAccountsReachedError);
public union BlockCustomerError(CustomerNotFoundError, ConcurrencyConflictError);   // use case without a rule error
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

```csharp
// Banking.Domain/Customers/CustomerName.cs — guard at the edge returns a Result; FromStorage skips the check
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

    [GeneratedRegex(CustomerConstants.NamePattern)]
    private static partial Regex NameRegex();
}
```

```csharp
// Banking.Domain/Accounts/Account.cs (excerpt) — aggregate: private ctor, factories, rule returns a Result, Raise an event
public sealed class Account : AggregateRoot
{
    public static Result<Account, OpenAccountRuleError> Open(Customer customer, int openAccounts, AccountName name, TimeProvider time)
    {
        if (customer.IsBlocked)
            return (OpenAccountRuleError)new CustomerBlockedError(customer.Id);   // one cast: case → union
        if (openAccounts >= AccountConstants.MaxAccountsPerCustomer)
            return (OpenAccountRuleError)new MaxAccountsReachedError(openAccounts + 1, AccountConstants.MaxAccountsPerCustomer);

        var openedAt = time.GetUtcNow();
        var account = new Account(AccountId.New(time), customer.Id, name, 0m, WithdrawalLimit.Default, openedAt,
            isClosed: false, isWelcomeBonusPaid: false, version: 0);
        account.Raise(new AccountOpened(account.Id, customer.Id, name, openedAt, IsFirstAccount: openAccounts == 0));
        return account;
    }

    public static Account FromStorage(/* every field */ long version) => new(/* … */);

    public Result<AccountClosedError> Deposit(Amount amount)   // no value: Result<TError>
    {
        if (IsClosed) return new AccountClosedError(Id);        // single error type: no cast
        Balance += amount.Value;
        return Result.Ok();
    }
}

// Banking.Domain/Accounts/AccountOpened.cs — domain event, stays in the module
public sealed record AccountOpened(AccountId AccountId, CustomerId CustomerId, AccountName Name, DateTimeOffset OpenedAt, bool IsFirstAccount)
    : IDomainEvent;

// Banking.Domain/Accounts/IAccountRepository.cs — port: whole aggregates, no IQueryable
public interface IAccountRepository
{
    Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken);
    Task<int> CountOpenAsync(CustomerId customerId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken);
}
```
