# Example: domain (Banking, open account, max 5 per customer)

Contents: constants · IDs · errors · translations · value object · aggregate · repository port.
Framework types (`Result`, `DomainError`, `AggregateRoot`, `ConcurrencyConflictError`) come from Moderato.

```csharp
// Banking.Domain.Shared/Accounts/AccountConstants.cs
public static class AccountConstants
{
    public const int MaxAccountsPerCustomer = 5;
    public const int NameMaxLength = 100;
    public const string NamePattern = @"^[\p{L}\p{N} .'-]+$";
}

// Banking.Domain.Shared/Customers/CustomerId.cs — default: long identity
public readonly record struct CustomerId(long Value);

// Banking.Domain.Shared/Accounts/AccountId.cs — Guid v7: ID needed before save (Location, event, idempotency)
public readonly record struct AccountId(Guid Value)
{
    public static AccountId New(TimeProvider time) => new(Guid.CreateVersion7(time.GetUtcNow()));
}

// Banking.Domain.Shared/Accounts/*Error.cs — code = translation key
public sealed record InvalidAccountNameError(string Reason) : DomainError("accounts.name-invalid");
public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");
public sealed record CustomerBlockedError(CustomerId CustomerId) : DomainError("accounts.customer-blocked");
public sealed record CustomerNotFoundError(CustomerId CustomerId) : DomainError("customers.not-found");

// Banking.Domain.Shared/Accounts/OpenAccountErrors.cs
public union OpenAccountRuleError(MaxAccountsReachedError, CustomerBlockedError);   // aggregate
public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,        // use case
    MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError);
```

```json
// locales/en.json (base language)
{
  "accounts.max-reached": "A customer can have at most {maximum, plural, one {# account} other {# accounts}}.",
  "@accounts.max-reached": { "description": "Too many accounts.", "placeholders": { "actual": { "type": "int" }, "maximum": { "type": "int" } } },
  "accounts.customer-blocked": "This customer is blocked and cannot open new accounts.",
  "accounts.name-invalid": "{reason, select, empty {The account name is required.} too-long {The account name is too long.} other {The account name is not valid.}}",
  "customers.not-found": "The customer does not exist.",
  "audit.accounts.opened": "Opened account {accountName}"
}
```

```csharp
// Banking.Domain/Accounts/AccountName.cs — guard at the edge returns a Result
public sealed partial record AccountName
{
    public string Value { get; }
    private AccountName(string value) => Value = value;

    public static Result<AccountName, InvalidAccountNameError> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new InvalidAccountNameError("empty");
        if (value.Length > AccountConstants.NameMaxLength) return new InvalidAccountNameError("too-long");
        if (!NameRegex().IsMatch(value)) return new InvalidAccountNameError("invalid-characters");
        return new AccountName(value.Trim());
    }

    [GeneratedRegex(AccountConstants.NamePattern)]
    private static partial Regex NameRegex();
}

// Banking.Domain/Accounts/CustomerAccounts.cs
public sealed class CustomerAccounts(CustomerId customerId, bool isBlocked, IEnumerable<Account> accounts, long version)
    : AggregateRoot(version)
{
    private readonly List<Account> _accounts = [.. accounts];

    public CustomerId CustomerId { get; } = customerId;
    public bool IsBlocked { get; private set; } = isBlocked;
    public IReadOnlyList<Account> Accounts => _accounts;
    public bool CanOpenAccount => !IsBlocked && _accounts.Count < AccountConstants.MaxAccountsPerCustomer;

    public Result<Account, OpenAccountRuleError> OpenAccount(AccountName name, TimeProvider time)
    {
        if (IsBlocked)
            return (OpenAccountRuleError)new CustomerBlockedError(CustomerId);   // explicit: case → union
        if (_accounts.Count >= AccountConstants.MaxAccountsPerCustomer)
            return (OpenAccountRuleError)new MaxAccountsReachedError(_accounts.Count + 1, AccountConstants.MaxAccountsPerCustomer);

        var account = new Account(AccountId.New(time), name, time.GetUtcNow());
        _accounts.Add(account);
        Raise(new AccountOpened(CustomerId, account.Id, name));
        return account;
    }
}

// Banking.Domain/Accounts/ICustomerAccountsRepository.cs — fully materialized, no IQueryable
public interface ICustomerAccountsRepository
{
    Task<CustomerAccounts?> GetAsync(CustomerId customerId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(CustomerAccounts customer, CancellationToken cancellationToken);
}
```
