# Example: tests

```csharp
// Banking.Domain.Tests/Builders/CustomerAccountsBuilder.cs — functional methods, always valid
public sealed class CustomerAccountsBuilder
{
    private static long _nextId;
    private readonly FakeTimeProvider _time = new();
    private readonly CustomerId _customerId = new(Interlocked.Increment(ref _nextId));
    private int _accountCount;
    private bool _isBlocked;

    public CustomerAccountsBuilder AsNewCustomer() { _accountCount = 0; _isBlocked = false; return this; }
    public CustomerAccountsBuilder AtAccountLimit() { _accountCount = AccountConstants.MaxAccountsPerCustomer; return this; }
    public CustomerAccountsBuilder AsBlockedCustomer() { _isBlocked = true; return this; }

    public CustomerAccounts Build() => new(_customerId, _isBlocked,
        Enumerable.Range(1, _accountCount).Select(_ => AccountMother.Default(_time)), version: 1);
}

// Banking.Domain.Tests/Accounts/OpeningAnAccount.cs — class + test names read as a specification
public sealed class OpeningAnAccount
{
    private readonly FakeTimeProvider _time = new();
    private readonly AccountName _name = AccountName.Create("Holiday savings").Value;

    [Fact]
    public void A_new_customer_can_open_an_account() =>
        Assert.True(new CustomerAccountsBuilder().AsNewCustomer().Build().OpenAccount(_name, _time).IsSuccess);

    [Fact]
    public void A_customer_at_the_limit_cannot_open_another_account()
    {
        var result = new CustomerAccountsBuilder().AtAccountLimit().Build().OpenAccount(_name, _time);

        var error = Assert.IsType<MaxAccountsReachedError>(result.Error.Value);
        Assert.Equal(6, error.Actual);
        Assert.Equal(5, error.Maximum);
    }

    [Fact]
    public void A_blocked_customer_cannot_open_an_account() =>
        Assert.IsType<CustomerBlockedError>(
            new CustomerAccountsBuilder().AsBlockedCustomer().Build().OpenAccount(_name, _time).Error.Value);

    [Fact]
    public void Opening_an_account_raises_AccountOpened()
    {
        var customer = new CustomerAccountsBuilder().AsNewCustomer().Build();
        customer.OpenAccount(_name, _time);
        Assert.Single(customer.Events.OfType<AccountOpened>());
    }
}
```

## Integration tests (`Banking.IntegrationTests`, Testcontainers, Bogus fixed seed)
|Scenario|Expect|
|-|-|
|POST|201 + `Location`; `AccountOpenedIntegrationEvent` in outbox with tenant, trace, audit scope|
|6th account|422, Problem Details `code`, `parameters`, translated `detail`|
|Same `Idempotency-Key` twice|Same response, one account|
|Two concurrent POSTs|One 201, one 409|
|GET + `If-None-Match` = ETag|304|
|Other tenant's customer|404|
|Audit|Scope `audit.accounts.opened` with field changes|
