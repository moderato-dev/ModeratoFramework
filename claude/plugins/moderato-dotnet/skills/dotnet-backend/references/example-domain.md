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

<!-- snippet: account-name-problem account-errors open-account-rule-error block-customer-error -->
```csharp
// Banking.Domain.Shared/Accounts/AccountNameProblem.cs — the reason of an error is an enum; its camelCase name is a `select` key in the translation.
public enum AccountNameProblem
{
    Empty,
    TooLong,
    InvalidCharacters,
}

// Banking.Domain.Shared/Accounts/Errors/AccountErrors.cs — one static partial class per aggregate (the feature template adds a part), a sealed record per error derived from its kind; code = translation key (`<area>.<kebab>`), parameters typed.
public static partial class AccountErrors
{
    public sealed record NotFound(AccountId AccountId) : NotFoundError("accounts.not-found");
    public sealed record Closed(AccountId AccountId) : StateConflictError("accounts.closed");
    public sealed record NotEmpty(decimal Balance) : RuleViolationError("accounts.not-empty");
    public sealed record MaxReached(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");

    public sealed record InsufficientFunds(decimal Balance, decimal Requested)
        : RuleViolationError("accounts.insufficient-funds");

    public sealed record WithdrawalLimitExceeded(decimal Limit, decimal Requested)
        : RuleViolationError("accounts.withdrawal-limit-exceeded");

    public sealed record InvalidName(AccountNameProblem Reason) : InvalidError("accounts.name-invalid");
    public sealed record InvalidAmount(AmountProblem Reason) : InvalidError("accounts.amount-invalid");
    public sealed record InvalidWithdrawalLimit(decimal Maximum) : InvalidError("accounts.withdrawal-limit-invalid");
}

// Banking.Domain.Shared/Accounts/Errors/OpenAccountRuleError.cs — the aggregate's rules.
public union OpenAccountRuleError(CustomerErrors.Blocked, AccountErrors.MaxReached);

// Banking.Domain.Shared/Customers/Errors/BlockCustomerError.cs — a use case without a rule error.
public union BlockCustomerError(CustomerErrors.NotFound, ConcurrencyConflictError);
```

```json
// Banking.Domain.Shared/locales/en.json (base language; nl.json next to it) — a key per error code and audit key
{
  "accounts.name-invalid": "{reason, select, empty {The account name is required.} tooLong {The account name is too long.} other {The account name contains characters that are not allowed.}}",
  "@accounts.name-invalid": { "description": "AccountErrors.InvalidName: 400 on Name." },
  "accounts.max-reached": "A customer can have at most {maximum, plural, one {# open account} other {# open accounts}}.",
  "@accounts.max-reached": { "description": "AccountErrors.MaxReached: 422.", "placeholders": { "actual": { "type": "int" }, "maximum": { "type": "int" } } },
  "customers.blocked": "This customer is blocked and cannot open accounts.",
  "audit.accounts.opened": "Opened account {accountName}"
}
```

<!-- snippet: customer-name -->
```csharp
// Banking.Domain.Shared/Customers/CustomerName.cs — generated value object: Create normalizes and validates into a Result, From skips the check (storage).
[ValueObject<string>]
public readonly partial record struct CustomerName
{
    private static CustomerErrors.InvalidName? Validate(string value)
    {
        if (value.Length == 0)
            return new CustomerErrors.InvalidName(CustomerNameProblem.Empty);

        if (value.Length > StringLengths.Name)
            return new CustomerErrors.InvalidName(CustomerNameProblem.TooLong);

        if (!NameRegex().IsMatch(value))
            return new CustomerErrors.InvalidName(CustomerNameProblem.InvalidCharacters);

        return null;
    }

    private static string Normalize(string value) => value.Trim();

    [GeneratedRegex(CustomerConstants.NamePattern)]
    private static partial Regex NameRegex();
}
```

<!-- snippet: account account-opened account-repository-port -->
```csharp
// Banking.Domain/Accounts/Account.cs — aggregate: private ctor, factories, a rule returns a Result, Raise an event.
public sealed class Account : AggregateRoot
{
    // … private constructor (EF Core binds it), properties with private setters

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

    // … Withdraw, Rename, ChangeWithdrawalLimit, Close, PayWelcomeBonus
}

// Banking.Domain/Accounts/Events/AccountOpened.cs — domain event: stays in the module.
public sealed record AccountOpened(
    AccountId AccountId, CustomerId CustomerId, AccountName Name, DateTimeOffset OpenedAt, bool IsFirstAccount)
    : IDomainEvent;

// Banking.Domain/Accounts/IAccountRepository.cs — port: whole aggregates, no IQueryable.
public interface IAccountRepository
{
    Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken);
    Task<int> CountOpenAsync(CustomerId customerId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken);
}
```
